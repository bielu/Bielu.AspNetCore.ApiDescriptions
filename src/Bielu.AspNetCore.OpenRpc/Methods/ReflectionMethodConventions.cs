using System.Reflection;
using Bielu.AspNetCore.OpenRpc.Attributes;
using Microsoft.AspNetCore.Routing;

namespace Bielu.AspNetCore.OpenRpc.Methods;

/// <summary>
/// How <see cref="ReflectionOpenRpcMethodProvider"/> maps a target class onto JSON-RPC methods: the rules a JSON-RPC
/// library applies when it exposes the class. The defaults use this package's own attributes; a library adapter
/// supplies its library's rules instead.
/// </summary>
internal sealed record ReflectionMethodConventions
{
    /// <summary>This package's own conventions, with an optional method-name transform.</summary>
    public static ReflectionMethodConventions Default(Func<string, string>? methodNameTransform = null) => new()
    {
        MethodNameTransform = methodNameTransform,
    };

    /// <summary>The method's name when set explicitly, which <see cref="MethodNameTransform"/> does not apply to.</summary>
    public Func<MethodInfo, string?> ExplicitName { get; init; } = method => method.GetCustomAttribute<OpenRpcMethodAttribute>()?.Name;

    /// <summary>Whether a public method is left out.</summary>
    public Func<MethodInfo, bool> IsIgnored { get; init; } = method => method.GetCustomAttribute<ExcludeFromDescriptionAttribute>() is not null;

    /// <summary>Turns a CLR method name into its JSON-RPC name.</summary>
    public Func<string, string>? MethodNameTransform { get; init; }

    /// <summary>A parameter's name when set explicitly; <see cref="ParameterNameTransform"/> still applies to it.</summary>
    public Func<ParameterInfo, string?> ExplicitParameterName { get; init; } = _ => null;

    /// <summary>Turns a parameter's name into its JSON-RPC param name.</summary>
    public Func<string, string>? ParameterNameTransform { get; init; }

    /// <summary>Whether the method takes its params as the properties of its single parameter, which must then be passed by name.</summary>
    public Func<MethodInfo, bool> UsesSingleObjectParameter { get; init; } = _ => false;

    /// <summary>Whether the server only accepts the method's params by name.</summary>
    public Func<MethodInfo, bool> RequiresNamedArguments { get; init; } = _ => false;
}
