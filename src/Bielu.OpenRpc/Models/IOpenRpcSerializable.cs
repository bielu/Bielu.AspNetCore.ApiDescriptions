using System.Text.Json.Nodes;

namespace Bielu.OpenRpc.Models;

/// <summary>Implemented by every model type, so the JSON and YAML writers share one traversal.</summary>
public interface IOpenRpcSerializable
{
    /// <summary>Builds this object's OpenRPC representation as a new <see cref="JsonNode"/> tree.</summary>
    /// <returns>A tree the caller owns; later changes to the model do not affect it.</returns>
    JsonNode ToJsonNode();
}
