using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Bielu.AspNetCore.OpenRpc.Attributes;
using Bielu.AspNetCore.OpenRpc.Schemas;
using Bielu.OpenRpc.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Bielu.AspNetCore.OpenRpc.Methods;

/// <summary>Describes the public instance methods of a JSON-RPC target class, the way JSON-RPC libraries expose them.</summary>
internal sealed class ReflectionOpenRpcMethodProvider(
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] Type targetType,
    ReflectionMethodConventions conventions) : IOpenRpcMethodProvider
{
    /// <summary>Describes <paramref name="targetType"/> by this package's own conventions.</summary>
    public ReflectionOpenRpcMethodProvider(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] Type targetType,
        Func<string, string>? nameTransform)
        : this(targetType, ReflectionMethodConventions.Default(nameTransform))
    {
    }

    public Task<IEnumerable<OpenRpcMethod>> GetMethodsAsync(OpenRpcMethodProviderContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var methods = targetType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(IsDescribed)
            // Declared methods first, in declaration order; GetMethods itself promises no order.
            .OrderBy(method => method.DeclaringType == targetType ? 0 : 1)
            .ThenBy(method => method.MetadataToken)
            .Select(method => Describe(method, context))
            .ToList();

        return Task.FromResult<IEnumerable<OpenRpcMethod>>(methods);
    }

    private bool IsDescribed(MethodInfo method) =>
        !method.IsSpecialName
        && !method.IsGenericMethodDefinition
        && method.DeclaringType != typeof(object)
        && !conventions.IsIgnored(method)
        && !IsDisposeMethod(method);

    private bool IsDisposeMethod(MethodInfo method) =>
        method.GetParameters().Length == 0
        && ((method.Name == nameof(IDisposable.Dispose) && typeof(IDisposable).IsAssignableFrom(targetType))
            || (method.Name == nameof(IAsyncDisposable.DisposeAsync) && typeof(IAsyncDisposable).IsAssignableFrom(targetType)));

    private OpenRpcMethod Describe(MethodInfo method, OpenRpcMethodProviderContext context)
    {
        var attribute = method.GetCustomAttribute<OpenRpcMethodAttribute>();
        var parameters = method.GetParameters().Where(p => p.ParameterType != typeof(CancellationToken)).ToArray();
        var nullability = new NullabilityInfoContext();
        var singleObject = parameters.Length == 1 && conventions.UsesSingleObjectParameter(method);
        var byName = singleObject || conventions.RequiresNamedArguments(method);

        // A property's order carries no meaning by name, so required ones go first, as the specification asks.
        // C# already puts parameters with defaults last.
        var descriptors = singleObject
            ? [.. ObjectProperties(parameters[0].ParameterType, context).OrderBy(descriptor => descriptor.Required == true ? 0 : 1)]
            : Parameters(parameters, nullability, context);

        return new OpenRpcMethod
        {
            Name = conventions.ExplicitName(method) ?? conventions.MethodNameTransform?.Invoke(method.Name) ?? method.Name,
            Summary = method.GetCustomAttribute<EndpointSummaryAttribute>()?.Summary,
            Description = method.GetCustomAttribute<EndpointDescriptionAttribute>()?.Description
                ?? method.GetCustomAttribute<DescriptionAttribute>()?.Description,
            Tags = Tags(method),
            ParamStructure = byName ? OpenRpcParamStructure.ByName : null,
            Params = [.. descriptors.Select(descriptor => (OpenRpcReferenceable<OpenRpcContentDescriptor>)descriptor)],
            Result = Result(method, attribute, nullability, context),
            Errors = Errors(method),
            Deprecated = method.GetCustomAttribute<ObsoleteAttribute>() is not null ? true : null,
        };
    }

    /// <summary>
    /// The params of a method. Only a default value makes a param optional: JSON-RPC servers bind a missing param to
    /// its default, and fail the call when a param without one is left out, even if it may be <see langword="null"/>.
    /// </summary>
    private List<OpenRpcContentDescriptor> Parameters(ParameterInfo[] parameters, NullabilityInfoContext nullability, OpenRpcMethodProviderContext context) =>
    [
        .. parameters.Select((parameter, i) => new OpenRpcContentDescriptor
        {
            Name = ParamName(conventions.ExplicitParameterName(parameter) ?? parameter.Name ?? $"arg{i}"),
            Description = parameter.GetCustomAttribute<DescriptionAttribute>()?.Description,
            Required = parameter.HasDefaultValue ? null : true,
            Schema = Schema(parameter.ParameterType, nullability.Create(parameter), context),
        }),
    ];

    /// <summary>
    /// The params of a method that takes them as the properties of its single parameter, as its JSON contract names
    /// them: the properties deserialization can fill, through a setter, a constructor parameter or by populating.
    /// </summary>
    private static List<OpenRpcContentDescriptor> ObjectProperties(Type type, OpenRpcMethodProviderContext context) =>
    [
        .. context.Schemas.SerializerOptions.GetTypeInfo(type).Properties
            .Where(property => property.Set is not null
                || property.AssociatedParameter is not null
                || property.ObjectCreationHandling == JsonObjectCreationHandling.Populate)
            .Select(property => new OpenRpcContentDescriptor
            {
                Name = property.Name,
                Required = property.IsRequired ? true : null,
                Schema = !property.PropertyType.IsValueType && property.IsSetNullable
                    ? OpenRpcSchemaRegistry.AllowNull(PropertySchema(type, property, context))
                    : PropertySchema(type, property, context),
            }),
    ];

    /// <summary>
    /// The schema of a property. A property's own converter or number handling is part of its containing type's
    /// contract, not of its own type's, so such a property's schema is taken from the containing type's schema.
    /// </summary>
    private static JsonNode PropertySchema(Type containingType, JsonPropertyInfo property, OpenRpcMethodProviderContext context)
    {
        if (property.CustomConverter is null && property.NumberHandling is null)
        {
            return context.Schemas.GetSchema(property.PropertyType);
        }

        return context.Schemas.GetPropertySchema(containingType, property.Name)
            ?? context.Schemas.GetSchema(property.PropertyType);
    }

    private string ParamName(string name) => conventions.ParameterNameTransform?.Invoke(name) ?? name;

    private static OpenRpcReferenceable<OpenRpcContentDescriptor>? Result(
        MethodInfo method, OpenRpcMethodAttribute? attribute, NullabilityInfoContext nullability, OpenRpcMethodProviderContext context)
    {
        if (attribute?.IsNotification == true)
        {
            return null;
        }

        var resultType = UnwrapTask(method.ReturnType);
        return new OpenRpcContentDescriptor
        {
            Name = "result",
            Schema = resultType is null
                ? new JsonObject { ["type"] = "null" }
                : Schema(resultType, ResultNullability(method, nullability), context),
        };
    }

    /// <summary>
    /// The schema of a param or result. The schema of a type does not know whether a reference type was declared
    /// nullable (<c>string?</c>), so that is read from the declaration and null is allowed here.
    /// </summary>
    private static JsonNode Schema(Type type, NullabilityInfo info, OpenRpcMethodProviderContext context)
    {
        var schema = context.Schemas.GetSchema(type);
        return !type.IsValueType && info.ReadState == NullabilityState.Nullable ? OpenRpcSchemaRegistry.AllowNull(schema) : schema;
    }

    /// <summary>The nullability of what a method's response carries, looking inside a <see cref="Task{TResult}"/> or <see cref="ValueTask{TResult}"/>.</summary>
    private static NullabilityInfo ResultNullability(MethodInfo method, NullabilityInfoContext nullability)
    {
        var info = nullability.Create(method.ReturnParameter);
        return UnwrapTask(method.ReturnType) != method.ReturnType ? info.GenericTypeArguments[0] : info;
    }

    /// <summary>The type a method's response carries, unwrapping tasks; <see langword="null"/> when it carries none.</summary>
    private static Type? UnwrapTask(Type returnType)
    {
        if (returnType == typeof(void) || returnType == typeof(Task) || returnType == typeof(ValueTask))
        {
            return null;
        }

        if (returnType.IsGenericType)
        {
            var definition = returnType.GetGenericTypeDefinition();
            if (definition == typeof(Task<>) || definition == typeof(ValueTask<>))
            {
                return returnType.GetGenericArguments()[0];
            }
        }

        return returnType;
    }

    private List<OpenRpcReferenceable<OpenRpcTag>>? Tags(MethodInfo method)
    {
        var names = (targetType.GetCustomAttribute<TagsAttribute>()?.Tags ?? [])
            .Concat(method.GetCustomAttribute<TagsAttribute>()?.Tags ?? [])
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return names.Count == 0
            ? null
            : names.Select(name => (OpenRpcReferenceable<OpenRpcTag>)new OpenRpcTag { Name = name }).ToList();
    }

    private List<OpenRpcReferenceable<OpenRpcError>>? Errors(MethodInfo method)
    {
        // A method's own declaration of a code replaces the class's.
        var errors = new Dictionary<int, OpenRpcErrorAttribute>();
        foreach (var error in targetType.GetCustomAttributes<OpenRpcErrorAttribute>().Concat(method.GetCustomAttributes<OpenRpcErrorAttribute>()))
        {
            errors[error.Code] = error;
        }

        return errors.Count == 0
            ? null
            : errors.Values
                .Select(error => (OpenRpcReferenceable<OpenRpcError>)new OpenRpcError { Code = error.Code, Message = error.Message })
                .ToList();
    }
}

/// <summary>Supplies methods given directly in the options, keeping their place among the other providers.</summary>
internal sealed class StaticOpenRpcMethodProvider(OpenRpcMethod method) : IOpenRpcMethodProvider
{
    public Task<IEnumerable<OpenRpcMethod>> GetMethodsAsync(OpenRpcMethodProviderContext context, CancellationToken cancellationToken) =>
        Task.FromResult<IEnumerable<OpenRpcMethod>>([method]);
}
