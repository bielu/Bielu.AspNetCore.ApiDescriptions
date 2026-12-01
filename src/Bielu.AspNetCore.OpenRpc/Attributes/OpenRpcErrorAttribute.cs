namespace Bielu.AspNetCore.OpenRpc.Attributes;

/// <summary>
/// Declares an application-defined error a JSON-RPC method may return. On a class, it applies to every method of
/// the class; a method's own declaration of the same code takes precedence.
/// </summary>
/// <example>
/// <code>
/// [OpenRpcError(404, "Pet not found.")]
/// public Pet GetPet(int id) => ...;
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
public sealed class OpenRpcErrorAttribute : Attribute
{
    /// <summary>Declares an error.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="message">A short description of the error.</param>
    public OpenRpcErrorAttribute(int code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Code = code;
        Message = message;
    }

    /// <summary>The error code.</summary>
    public int Code { get; }

    /// <summary>A short description of the error.</summary>
    public string Message { get; }
}
