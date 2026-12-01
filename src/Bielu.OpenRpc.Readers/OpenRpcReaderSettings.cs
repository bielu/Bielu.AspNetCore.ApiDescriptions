namespace Bielu.OpenRpc.Readers;

/// <summary>Options for <see cref="OpenRpcStringReader"/>, <see cref="OpenRpcTextReader"/> and <see cref="OpenRpcStreamReader"/>.</summary>
public sealed class OpenRpcReaderSettings
{
    /// <summary>
    /// When <see langword="true"/> (the default), a field that is neither a fixed field nor <c>x-</c>-prefixed is kept
    /// in the object's extensions without comment. When <see langword="false"/>, each one also produces a warning.
    /// </summary>
    /// <remarks>
    /// Objects the specification does not allow to be extended (Error, Server Variable, Example Pairing,
    /// Components, Reference) have nowhere to keep such a field, so it is dropped with a warning either way.
    /// </remarks>
    public bool IgnoreUnrecognizedFields { get; set; } = true;
}
