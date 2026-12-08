using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Bielu.AspNetCore.OpenRpc.Methods;
using Microsoft.AspNetCore.Routing;
using StreamJsonRpc;

namespace Bielu.AspNetCore.OpenRpc.StreamJsonRpc;

/// <summary>Describes StreamJsonRpc targets in an OpenRPC document.</summary>
public static class StreamJsonRpcOpenRpcOptionsExtensions
{
    /// <summary>
    /// Describes the methods StreamJsonRpc exposes for <typeparamref name="TTarget"/>: the target's public instance
    /// methods, named and shaped as <c>JsonRpc.AddLocalRpcTarget</c> would expose them.
    /// </summary>
    /// <typeparam name="TTarget">The target class passed to <c>AddLocalRpcTarget</c>.</typeparam>
    /// <param name="options">The OpenRPC options.</param>
    /// <param name="targetOptions">
    /// The <see cref="JsonRpcTargetOptions"/> passed to <c>AddLocalRpcTarget</c>, so the document applies the same
    /// <see cref="JsonRpcTargetOptions.MethodNameTransform"/>, <see cref="JsonRpcTargetOptions.ParameterNameTransform"/>,
    /// <see cref="JsonRpcTargetOptions.UseSingleObjectParameterDeserialization"/> and
    /// <see cref="JsonRpcTargetOptions.ClientRequiresNamedArguments"/>.
    /// </param>
    /// <returns>The options, for chaining.</returns>
    /// <remarks>
    /// <c>[JsonRpcMethod]</c> sets a method's name, which <see cref="JsonRpcTargetOptions.MethodNameTransform"/> still
    /// applies to, and, per method, the single-object and named-argument settings; <c>[JsonRpcIgnore]</c> leaves a method
    /// out. Both are found on the method or on the interface method it implements, as StreamJsonRpc finds them.
    /// <c>[JsonRpcParameter]</c> names a parameter. This package's <c>[OpenRpcMethod]</c> does not name a method, since
    /// StreamJsonRpc does not read it; it, <c>[OpenRpcError]</c> and the ASP.NET Core endpoint attributes still describe
    /// the rest. Non-public methods are not described, even with <see cref="JsonRpcTargetOptions.AllowNonPublicInvocation"/>.
    /// </remarks>
    /// <example>
    /// <code>
    /// var targetOptions = new JsonRpcTargetOptions { MethodNameTransform = CommonMethodNameTransforms.CamelCase };
    /// builder.Services.AddOpenRpc(options => options.AddStreamJsonRpcTarget&lt;Calculator&gt;(targetOptions));
    /// // ...
    /// jsonRpc.AddLocalRpcTarget(calculator, targetOptions);
    /// </code>
    /// </example>
    public static OpenRpcOptions AddStreamJsonRpcTarget<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods | DynamicallyAccessedMemberTypes.Interfaces)] TTarget>(
        this OpenRpcOptions options,
        JsonRpcTargetOptions? targetOptions = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        targetOptions ??= new JsonRpcTargetOptions();
        var transform = targetOptions.MethodNameTransform;
        var conventions = new ReflectionMethodConventions
        {
            // StreamJsonRpc transforms explicit names too.
            ExplicitName = method => FindAttribute<JsonRpcMethodAttribute, TTarget>(method)?.Name is { } name
                ? transform?.Invoke(name) ?? name
                : null,
            IsIgnored = method => FindAttribute<JsonRpcIgnoreAttribute, TTarget>(method) is not null
                || method.GetCustomAttribute<ExcludeFromDescriptionAttribute>() is not null,
            MethodNameTransform = transform,
            // Only the implementation's parameter attribute counts; StreamJsonRpc ignores one on the interface.
            ExplicitParameterName = parameter => parameter.GetCustomAttribute<JsonRpcParameterAttribute>()?.Name,
            ParameterNameTransform = targetOptions.ParameterNameTransform,
            UsesSingleObjectParameter = method => targetOptions.UseSingleObjectParameterDeserialization
                || FindAttribute<JsonRpcMethodAttribute, TTarget>(method)?.UseSingleObjectParameterDeserialization == true,
            RequiresNamedArguments = method => targetOptions.ClientRequiresNamedArguments
                || FindAttribute<JsonRpcMethodAttribute, TTarget>(method)?.ClientRequiresNamedArguments == true,
        };

        return options.AddMethodProvider(new ReflectionOpenRpcMethodProvider(typeof(TTarget), conventions));
    }

    /// <summary>
    /// A StreamJsonRpc attribute of a target method: on the method itself, or else on an interface method it implements,
    /// as StreamJsonRpc looks it up.
    /// </summary>
    internal static TAttribute? FindAttribute<TAttribute, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods | DynamicallyAccessedMemberTypes.Interfaces)] TTarget>(MethodInfo method)
        where TAttribute : Attribute
    {
        if (method.GetCustomAttribute<TAttribute>() is { } own)
        {
            return own;
        }

        foreach (var contract in typeof(TTarget).GetInterfaces())
        {
            var map = typeof(TTarget).GetInterfaceMap(contract);
            // Compared by handle: the same method reflected through another type is not equal.
            var index = Array.FindIndex(map.TargetMethods, target => target.MethodHandle == method.MethodHandle);
            if (index >= 0 && map.InterfaceMethods[index].GetCustomAttribute<TAttribute>() is { } inherited)
            {
                return inherited;
            }
        }

        return null;
    }
}
