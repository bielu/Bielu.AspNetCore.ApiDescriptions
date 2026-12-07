namespace Bielu.OpenRpc.Readers;

/// <summary>Reads an OpenRPC document from a <see cref="Stream"/>, as JSON or YAML.</summary>
public static class OpenRpcStreamReader
{
    /// <summary>Reads the OpenRPC document <paramref name="stream"/> holds, reading it to the end and leaving it open.</summary>
    /// <param name="stream">The stream to read.</param>
    /// <param name="settings">Reader settings; defaults are used when omitted.</param>
    /// <returns>The parsed document and the diagnostics collected while reading it.</returns>
    public static OpenRpcReadResult Read(Stream stream, OpenRpcReaderSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using var reader = new StreamReader(stream, leaveOpen: true);
        return OpenRpcStringReader.Read(reader.ReadToEnd(), settings);
    }
}
