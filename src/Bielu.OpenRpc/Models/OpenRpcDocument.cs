using System.Text.Json.Nodes;

namespace Bielu.OpenRpc.Models;

/// <summary>OpenRPC Object: the root of an OpenRPC document.</summary>
public sealed class OpenRpcDocument : IOpenRpcSerializable, IOpenRpcExtensible
{
    /// <summary>
    /// The version of the OpenRPC Specification the document uses, for example <c>1.4.1</c>. Not the API's
    /// version, which is <see cref="OpenRpcInfo.Version"/>. Parse it with <see cref="OpenRpcVersionExtensions.TryParse"/>.
    /// </summary>
    public required string OpenRpc { get; set; }

    /// <summary>Metadata about the API.</summary>
    public required OpenRpcInfo Info { get; set; }

    /// <summary>The servers the API is available on. When absent or empty, the specification's default is a server with URL <c>localhost</c>.</summary>
    public IList<OpenRpcServer>? Servers { get; set; }

    /// <summary>The methods the API provides. Required, but may be empty.</summary>
    public required IList<OpenRpcReferenceable<OpenRpcMethod>> Methods { get; set; }

    /// <summary>Reusable objects referenced from elsewhere in the document.</summary>
    public OpenRpcComponents? Components { get; set; }

    /// <summary>Additional external documentation.</summary>
    public OpenRpcExternalDocs? ExternalDocs { get; set; }

    /// <summary>The <c>$schema</c> field: the URI of the meta-schema the document conforms to, used by editors.</summary>
    public string? Schema { get; set; }

    /// <inheritdoc />
    public IDictionary<string, JsonNode?>? Extensions { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode()
    {
        var obj = new JsonObject().AddOptional("$schema", Schema);
        obj["openrpc"] = OpenRpc;
        obj["info"] = Info.ToJsonNode();
        return obj.AddOptional("externalDocs", ExternalDocs)
            .AddList("servers", Servers)
            .AddList("methods", Methods)
            .AddOptional("components", Components)
            .AddExtensions(Extensions);
    }
}
