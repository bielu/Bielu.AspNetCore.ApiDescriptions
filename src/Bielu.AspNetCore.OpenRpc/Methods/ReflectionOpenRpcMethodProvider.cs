using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json.Nodes;
using Bielu.AspNetCore.OpenRpc.Attributes;
using Bielu.OpenRpc.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Bielu.AspNetCore.OpenRpc.Methods;

/// <summary>Describes the public instance methods of a JSON-RPC target class, the way JSON-RPC libraries expose them.</summary>
internal sealed class ReflectionOpenRpcMethodProvider(
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] Type targetType,
    Func<string, string>? nameTransform) : IOpenRpcMethodProvider
{
    public Task<IEnumerable<OpenRpcMethod>> GetMethodsAsync(OpenRpcMethodProviderContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var nullability = new NullabilityInfoContext();
        var methods = targetType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(IsDescribed)
            // Declared methods first, in declaration order; GetMethods itself promises no order.
            .OrderBy(method => method.DeclaringType == targetType ? 0 : 1)
            .ThenBy(method => method.MetadataToken)
            .Select(method => Describe(method, context, nullability))
            .ToList();

        return Task.FromResult<IEnumerable<OpenRpcMethod>>(methods);
    }

    private bool IsDescribed(MethodInfo method) =>
        !method.IsSpecialName
        && !method.IsGenericMethodDefinition
        && method.DeclaringType != typeof(object)
        && method.GetCustomAttribute<ExcludeFromDescriptionAttribute>() is null
        && !IsDisposeMethod(method);

    private bool IsDisposeMethod(MethodInfo method) =>
        method.GetParameters().Length == 0
        && ((method.Name == nameof(IDisposable.Dispose) && typeof(IDisposable).IsAssignableFrom(targetType))
            || (method.Name == nameof(IAsyncDisposable.DisposeAsync) && typeof(IAsyncDisposable).IsAssignableFrom(targetType)));

    private OpenRpcMethod Describe(MethodInfo method, OpenRpcMethodProviderContext context, NullabilityInfoContext nullability)
    {
        var attribute = method.GetCustomAttribute<OpenRpcMethodAttribute>();
        var parameters = method.GetParameters().Where(p => p.ParameterType != typeof(CancellationToken)).ToArray();
        var required = RequiredFlags(parameters, nullability);

        return new OpenRpcMethod
        {
            Name = attribute?.Name ?? nameTransform?.Invoke(method.Name) ?? method.Name,
            Summary = method.GetCustomAttribute<EndpointSummaryAttribute>()?.Summary,
            Description = method.GetCustomAttribute<EndpointDescriptionAttribute>()?.Description
                ?? method.GetCustomAttribute<DescriptionAttribute>()?.Description,
            Tags = Tags(method),
            Params = parameters
                .Select((parameter, i) => (OpenRpcReferenceable<OpenRpcContentDescriptor>)new OpenRpcContentDescriptor
                {
                    Name = parameter.Name ?? $"arg{i}",
                    Description = parameter.GetCustomAttribute<DescriptionAttribute>()?.Description,
                    Required = required[i] ? true : null,
                    Schema = context.Schemas.GetSchema(parameter.ParameterType),
                })
                .ToList(),
            Result = Result(method, attribute, context),
            Errors = Errors(method),
            Deprecated = method.GetCustomAttribute<ObsoleteAttribute>() is not null ? true : null,
        };
    }

    /// <summary>
    /// Which params are required. A param is optional when it has a default value or may be <see langword="null"/>;
    /// but a param before a required one is required too, since a by-position call cannot leave it out.
    /// </summary>
    private static bool[] RequiredFlags(ParameterInfo[] parameters, NullabilityInfoContext nullability)
    {
        var required = new bool[parameters.Length];
        var laterRequired = false;
        for (var i = parameters.Length - 1; i >= 0; i--)
        {
            var parameter = parameters[i];
            var optional = parameter.HasDefaultValue
                || parameter.IsOptional
                || Nullable.GetUnderlyingType(parameter.ParameterType) is not null
                || (!parameter.ParameterType.IsValueType && nullability.Create(parameter).ReadState == NullabilityState.Nullable);
            required[i] = !optional || laterRequired;
            laterRequired |= required[i];
        }

        return required;
    }

    private static OpenRpcReferenceable<OpenRpcContentDescriptor>? Result(MethodInfo method, OpenRpcMethodAttribute? attribute, OpenRpcMethodProviderContext context)
    {
        if (attribute?.IsNotification == true)
        {
            return null;
        }

        var resultType = UnwrapTask(method.ReturnType);
        return new OpenRpcContentDescriptor
        {
            Name = "result",
            Schema = resultType is null ? new JsonObject { ["type"] = "null" } : context.Schemas.GetSchema(resultType),
        };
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
