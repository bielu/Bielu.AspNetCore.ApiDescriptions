using System.Text.Json.Nodes;

namespace Bielu.OpenRpc.Models;

/// <summary>Content Descriptor Object: describes a method's parameter or result.</summary>
public sealed class OpenRpcContentDescriptor : IOpenRpcSerializable, IOpenRpcExtensible
{
    /// <summary>The name of the content. For a parameter passed by name, this is its key.</summary>
    public required string Name { get; set; }

    /// <summary>A short summary of the content.</summary>
    public string? Summary { get; set; }

    /// <summary>A verbose explanation of the content. GitHub Flavored Markdown may be used.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// The JSON Schema (draft 07) of the content: a schema object, a boolean, or a <c>$ref</c> object such as
    /// <c>{ "$ref": "#/components/schemas/Pet" }</c>.
    /// </summary>
    public required JsonNode Schema { get; set; }

    /// <summary>Whether the content is required; <see langword="false"/> when absent.</summary>
    public bool? Required { get; set; }

    /// <summary>Whether the content is deprecated; <see langword="false"/> when absent.</summary>
    public bool? Deprecated { get; set; }

    /// <inheritdoc />
    public IDictionary<string, JsonNode?>? Extensions { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject { ["name"] = Name }
        .AddOptional("summary", Summary)
        .AddOptional("description", Description)
        .AddOptional("required", Required)
        .AddOptionalRaw("schema", Schema)
        .AddOptional("deprecated", Deprecated)
        .AddExtensions(Extensions);
}

/// <summary>Error Object: an application-defined error a method may return.</summary>
public sealed class OpenRpcError : IOpenRpcSerializable
{
    /// <summary>The error code. Codes from -32768 to -32000 are reserved for errors JSON-RPC predefines.</summary>
    public required int Code { get; set; }

    /// <summary>A short description of the error, ideally one sentence.</summary>
    public required string Message { get; set; }

    /// <summary>Additional information about the error, of any type.</summary>
    public JsonNode? Data { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject { ["code"] = Code, ["message"] = Message }
        .AddOptionalRaw("data", Data);
}
