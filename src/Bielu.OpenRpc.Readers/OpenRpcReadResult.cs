using Bielu.OpenRpc.Models;
using Bielu.OpenRpc.Validation;

namespace Bielu.OpenRpc.Readers;

/// <summary>The outcome of reading an OpenRPC document: the parsed <see cref="Document"/> and the <see cref="Diagnostics"/> collected.</summary>
public sealed class OpenRpcReadResult
{
    /// <summary>
    /// The parsed document. Set even when <see cref="Diagnostics"/> reports errors, with missing required fields
    /// filled with defaults so partial results stay inspectable; <see langword="null"/> only when the input is not
    /// JSON or YAML at all.
    /// </summary>
    public OpenRpcDocument? Document { get; init; }

    /// <summary>The errors and warnings collected while reading. These are about the document's shape; run <see cref="OpenRpcValidator"/> for the specification's other rules.</summary>
    public required IReadOnlyList<OpenRpcDiagnostic> Diagnostics { get; init; }

    /// <summary>Whether any diagnostic is an error.</summary>
    public bool HasErrors => Diagnostics.Any(d => !d.IsWarning);
}
