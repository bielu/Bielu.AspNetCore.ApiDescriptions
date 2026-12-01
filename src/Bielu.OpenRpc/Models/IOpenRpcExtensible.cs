using System.Text.Json.Nodes;

namespace Bielu.OpenRpc.Models;

/// <summary>An object the specification allows to carry Specification Extensions: fields whose names start with <c>x-</c>.</summary>
public interface IOpenRpcExtensible
{
    /// <summary>The extension fields, or <see langword="null"/> when there are none.</summary>
    /// <remarks>
    /// Written as they are. <see cref="Validation.OpenRpcValidator"/> reports a key without the <c>x-</c> prefix
    /// as an error, so a document read with an unrecognized field can still be written back unchanged.
    /// </remarks>
    IDictionary<string, JsonNode?>? Extensions { get; set; }
}
