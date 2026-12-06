using Bielu.OpenRpc.Models;
using Bielu.Spec.Shared;

namespace Bielu.OpenRpc.Writers;

/// <summary>Writes OpenRPC models as YAML text.</summary>
/// <remarks>
/// The specification itself only describes JSON documents. YAML is offered for tooling and for reading by humans,
/// and holds the same tree as the JSON output.
/// </remarks>
public static class OpenRpcYamlWriter
{
    /// <summary>Serializes <paramref name="value"/>, usually an <see cref="OpenRpcDocument"/>, as YAML.</summary>
    /// <param name="value">The model to serialize.</param>
    /// <returns>The YAML text.</returns>
    public static string Write(IOpenRpcSerializable value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return JsonNodeToYamlConverter.Serialize(value.ToJsonNode());
    }
}
