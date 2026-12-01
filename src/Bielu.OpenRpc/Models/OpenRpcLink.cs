using System.Text.Json.Nodes;

namespace Bielu.OpenRpc.Models;

/// <summary>Link Object: a method that can be called with values from another method's result.</summary>
public sealed class OpenRpcLink : IOpenRpcSerializable, IOpenRpcExtensible
{
    /// <summary>The name of the link.</summary>
    public string? Name { get; set; }

    /// <summary>A short summary of the link.</summary>
    public string? Summary { get; set; }

    /// <summary>A description of the link. GitHub Flavored Markdown may be used.</summary>
    public string? Description { get; set; }

    /// <summary>The name of an existing method in this document. Relative method values are not permitted.</summary>
    public string? Method { get; set; }

    /// <summary>The params to pass to <see cref="Method"/>, by name: a constant, or a runtime expression evaluated against the result.</summary>
    public IDictionary<string, JsonNode?>? Params { get; set; }

    /// <summary>The server to call <see cref="Method"/> on, overriding the method's servers.</summary>
    public OpenRpcServer? Server { get; set; }

    /// <inheritdoc />
    public IDictionary<string, JsonNode?>? Extensions { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject()
        .AddOptional("name", Name)
        .AddOptional("summary", Summary)
        .AddOptional("description", Description)
        .AddOptional("method", Method)
        .AddRawMap("params", Params)
        .AddOptional("server", Server)
        .AddExtensions(Extensions);
}

/// <summary>Example Pairing Object: a call of a method, as example params and an example result.</summary>
public sealed class OpenRpcExamplePairing : IOpenRpcSerializable
{
    /// <summary>The name of the example pairing.</summary>
    public required string Name { get; set; }

    /// <summary>A verbose explanation of the example pairing.</summary>
    public string? Description { get; set; }

    /// <summary>Example params, in the order of the method's params.</summary>
    public required IList<OpenRpcReferenceable<OpenRpcExample>> Params { get; set; }

    /// <summary>The example result. When absent, the pairing shows the method called as a notification.</summary>
    public OpenRpcReferenceable<OpenRpcExample>? Result { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject { ["name"] = Name }
        .AddOptional("description", Description)
        .AddList("params", Params)
        .AddOptional("result", Result);
}

/// <summary>Example Object: an example value of a param or result.</summary>
public sealed class OpenRpcExample : IOpenRpcSerializable, IOpenRpcExtensible
{
    /// <summary>The name of the example.</summary>
    public required string Name { get; set; }

    /// <summary>A short summary of the example.</summary>
    public string? Summary { get; set; }

    /// <summary>A verbose explanation of the example. GitHub Flavored Markdown may be used.</summary>
    public string? Description { get; set; }

    /// <summary>The example value. Required; <see langword="null"/> is written as the JSON value <c>null</c>.</summary>
    public required JsonNode? Value { get; set; }

    /// <inheritdoc />
    public IDictionary<string, JsonNode?>? Extensions { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode()
    {
        var obj = new JsonObject { ["name"] = Name }
            .AddOptional("summary", Summary)
            .AddOptional("description", Description);
        obj["value"] = Value?.DeepClone();
        return obj.AddExtensions(Extensions);
    }
}
