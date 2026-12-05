namespace Bielu.AspNetCore.OpenRpc.Attributes;

/// <summary>Sets how a public method of a JSON-RPC target class is described in the OpenRPC document.</summary>
/// <remarks>
/// Methods do not need this attribute to be described. For the rest of the description, use the attributes ASP.NET Core
/// already defines for endpoints: <c>[EndpointSummary]</c>, <c>[EndpointDescription]</c> (or <c>[Description]</c>),
/// <c>[Tags]</c>, <c>[ExcludeFromDescription]</c> and <c>[Obsolete]</c>.
/// </remarks>
/// <example>
/// <code>
/// public sealed class Calculator
/// {
///     [OpenRpcMethod("calc.add")]
///     public int Add(int a, int b) => a + b;
///
///     [OpenRpcMethod(IsNotification = true)]
///     public void Log(string message) { }
/// }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method, Inherited = true)]
public sealed class OpenRpcMethodAttribute : Attribute
{
    /// <summary>Describes the method under its own name.</summary>
    public OpenRpcMethodAttribute()
    {
    }

    /// <summary>Describes the method under <paramref name="name"/>, the JSON-RPC method name clients call.</summary>
    /// <param name="name">The JSON-RPC method name.</param>
    public OpenRpcMethodAttribute(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    /// <summary>The JSON-RPC method name, or <see langword="null"/> to use the CLR method's name.</summary>
    public string? Name { get; }

    /// <summary>
    /// Whether the method is only called as a notification, with no response. Its description then has no
    /// <c>result</c>. A method returning <see langword="void"/> or a non-generic task is otherwise described with a
    /// <c>null</c> result, since a request for it still gets a response.
    /// </summary>
    public bool IsNotification { get; set; }
}
