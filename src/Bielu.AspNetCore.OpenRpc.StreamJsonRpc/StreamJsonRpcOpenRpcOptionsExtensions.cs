using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Bielu.AspNetCore.OpenRpc.Attributes;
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
    /// <c>[JsonRpcMethod]</c> sets a method's name and, per method, the single-object and named-argument settings;
    /// <c>[JsonRpcIgnore]</c> leaves a method out. This package's <c>[OpenRpcMethod]</c>, <c>[OpenRpcError]</c> and the
    /// ASP.NET Core endpoint attributes still describe the rest. Non-public methods are not described, even with
    /// <see cref="JsonRpcTargetOptions.AllowNonPublicInvocation"/>.
    /// </remarks>
    /// <example>
    /// <code>
    /// var targetOptions = new JsonRpcTargetOptions { MethodNameTransform = CommonMethodNameTransforms.CamelCase };
    /// builder.Services.AddOpenRpc(options => options.AddStreamJsonRpcTarget&lt;Calculator&gt;(targetOptions));
    /// // ...
    /// jsonRpc.AddLocalRpcTarget(calculator, targetOptions);
    /// </code>
    /// </example>
    public static OpenRpcOptions AddStreamJsonRpcTarget<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] TTarget>(
        this OpenRpcOptions options,
        JsonRpcTargetOptions? targetOptions = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        targetOptions ??= new JsonRpcTargetOptions();
        var conventions = new ReflectionMethodConventions
        {
            ExplicitName = method => method.GetCustomAttribute<JsonRpcMethodAttribute>()?.Name
                ?? method.GetCustomAttribute<OpenRpcMethodAttribute>()?.Name,
            IsIgnored = method => method.GetCustomAttribute<JsonRpcIgnoreAttribute>() is not null
                || method.GetCustomAttribute<ExcludeFromDescriptionAttribute>() is not null,
            MethodNameTransform = targetOptions.MethodNameTransform,
            ParameterNameTransform = targetOptions.ParameterNameTransform,
            UsesSingleObjectParameter = method => targetOptions.UseSingleObjectParameterDeserialization
                || method.GetCustomAttribute<JsonRpcMethodAttribute>()?.UseSingleObjectParameterDeserialization == true,
            RequiresNamedArguments = method => targetOptions.ClientRequiresNamedArguments
                || method.GetCustomAttribute<JsonRpcMethodAttribute>()?.ClientRequiresNamedArguments == true,
        };

        return options.AddMethodProvider(new ReflectionOpenRpcMethodProvider(typeof(TTarget), conventions));
    }
}
