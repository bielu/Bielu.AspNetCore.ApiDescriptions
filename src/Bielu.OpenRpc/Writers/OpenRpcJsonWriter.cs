using System.Text.Json;
using Bielu.OpenRpc.Models;

namespace Bielu.OpenRpc.Writers;

/// <summary>Writes OpenRPC models as JSON text.</summary>
public static class OpenRpcJsonWriter
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
    private static readonly JsonSerializerOptions Compact = new() { WriteIndented = false };

    /// <summary>Serializes <paramref name="value"/>, usually an <see cref="OpenRpcDocument"/>, as JSON.</summary>
    /// <param name="value">The model to serialize.</param>
    /// <param name="indented">Whether to indent the JSON.</param>
    /// <returns>The JSON text.</returns>
    public static string Write(IOpenRpcSerializable value, bool indented = true)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value.ToJsonNode().ToJsonString(indented ? Indented : Compact);
    }
}
