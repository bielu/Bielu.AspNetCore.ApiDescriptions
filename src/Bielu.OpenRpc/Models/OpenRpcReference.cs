using System.Text.Json.Nodes;

namespace Bielu.OpenRpc.Models;

/// <summary>Reference Object: points at another object, in this document or another one, by URI.</summary>
public sealed class OpenRpcReference : IOpenRpcSerializable
{
    /// <summary>The reference, for example <c>#/components/contentDescriptors/Limit</c>.</summary>
    public required string Ref { get; set; }

    /// <summary>Creates a reference to an entry of <see cref="OpenRpcComponents"/>.</summary>
    /// <param name="section">The components section, for example <c>contentDescriptors</c>.</param>
    /// <param name="name">The entry's key in that section.</param>
    /// <returns>
    /// A reference to <c>#/components/{section}/{name}</c>, with <paramref name="name"/> escaped as a JSON Pointer
    /// token and then percent-encoded for the URI fragment, so a name such as <c>a%20b</c> is not decoded to <c>a b</c>.
    /// </returns>
    public static OpenRpcReference ToComponent(string section, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(section);
        ArgumentException.ThrowIfNullOrEmpty(name);

        var token = Uri.EscapeDataString(name.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal));
        return new OpenRpcReference { Ref = $"#/components/{section}/{token}" };
    }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject { ["$ref"] = Ref };
}

/// <summary>
/// A value that the specification allows to be either the object itself or a <see cref="OpenRpcReference"/>
/// to it. Exactly one of <see cref="Value"/> and <see cref="Reference"/> is set.
/// </summary>
/// <typeparam name="T">The object type.</typeparam>
public sealed class OpenRpcReferenceable<T> : IOpenRpcSerializable
    where T : class, IOpenRpcSerializable
{
    /// <summary>The object, when it is given inline.</summary>
    public T? Value { get; set; }

    /// <summary>The reference, when the object is referenced.</summary>
    public OpenRpcReference? Reference { get; set; }

    /// <summary>Whether this is a reference rather than an inline object.</summary>
    public bool IsReference => Reference is not null;

    /// <summary>Wraps an inline object.</summary>
    /// <param name="value">The object.</param>
    /// <returns>The wrapper.</returns>
    public static OpenRpcReferenceable<T> Of(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new OpenRpcReferenceable<T> { Value = value };
    }

    /// <summary>Wraps a reference.</summary>
    /// <param name="reference">The reference.</param>
    /// <returns>The wrapper.</returns>
    public static OpenRpcReferenceable<T> Of(OpenRpcReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return new OpenRpcReferenceable<T> { Reference = reference };
    }

    /// <summary>Wraps an inline object.</summary>
    /// <param name="value">The object.</param>
    public static implicit operator OpenRpcReferenceable<T>(T value) => Of(value);

    /// <summary>Wraps a reference.</summary>
    /// <param name="reference">The reference.</param>
    public static implicit operator OpenRpcReferenceable<T>(OpenRpcReference reference) => Of(reference);

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Neither <see cref="Value"/> nor <see cref="Reference"/> is set.</exception>
    public JsonNode ToJsonNode() =>
        Reference?.ToJsonNode()
        ?? Value?.ToJsonNode()
        ?? throw new InvalidOperationException($"Either {nameof(Value)} or {nameof(Reference)} must be set.");
}
