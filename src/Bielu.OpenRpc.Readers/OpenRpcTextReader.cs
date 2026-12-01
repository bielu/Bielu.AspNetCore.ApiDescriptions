namespace Bielu.OpenRpc.Readers;

/// <summary>Reads an OpenRPC document from a <see cref="TextReader"/>, as JSON or YAML.</summary>
public static class OpenRpcTextReader
{
    /// <summary>Reads the OpenRPC document <paramref name="reader"/> holds, reading it to the end.</summary>
    /// <param name="reader">The text to read.</param>
    /// <param name="settings">Reader settings; defaults are used when omitted.</param>
    /// <returns>The parsed document and the diagnostics collected while reading it.</returns>
    public static OpenRpcReadResult Read(TextReader reader, OpenRpcReaderSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(reader);

        return OpenRpcStringReader.Read(reader.ReadToEnd(), settings);
    }
}
