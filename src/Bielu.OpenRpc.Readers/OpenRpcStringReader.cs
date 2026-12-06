using System.Text.Json;
using System.Text.Json.Nodes;
using Bielu.OpenRpc.Validation;
using Bielu.Spec.Shared;

namespace Bielu.OpenRpc.Readers;

/// <summary>Reads an OpenRPC document from a JSON or YAML string.</summary>
public static class OpenRpcStringReader
{
    private static readonly JsonDocumentOptions DocumentOptions = new() { AllowDuplicateProperties = false };

    /// <summary>Reads the OpenRPC document in <paramref name="content"/>.</summary>
    /// <param name="content">The JSON or YAML text.</param>
    /// <param name="settings">Reader settings; defaults are used when omitted.</param>
    /// <returns>The parsed document and the diagnostics collected while reading it. Malformed input produces diagnostics, not exceptions.</returns>
    public static OpenRpcReadResult Read(string content, OpenRpcReaderSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(content);

        var diagnostics = new List<OpenRpcDiagnostic>();
        var context = new ParsingContext(settings ?? new OpenRpcReaderSettings(), diagnostics);

        JsonNode? root;
        try
        {
            root = ParseRoot(content);
        }
        catch (Exception ex)
        {
            context.Error("/", $"Failed to parse document: {ex.Message}");
            return new OpenRpcReadResult { Document = null, Diagnostics = diagnostics };
        }

        var document = new OpenRpcV1Deserializer(context).Deserialize(root);
        return new OpenRpcReadResult { Document = document, Diagnostics = diagnostics };
    }

    /// <summary>Parses <paramref name="content"/> as JSON when it looks like JSON, falling back to YAML.</summary>
    /// <remarks>
    /// A YAML flow mapping such as <c>{ openrpc: 1.4.1, ... }</c> also starts with <c>{</c>, so a failed JSON parse
    /// falls through to YAML rather than being reported.
    /// </remarks>
    private static JsonNode? ParseRoot(string content)
    {
        // A repeated member name would otherwise surface only when the deserializer first reads that object, as an
        // ArgumentException; rejecting it here reports it as a parse diagnostic. The YAML parser rejects duplicate keys too.
        if (LooksLikeJson(content))
        {
            try
            {
                return JsonNode.Parse(content, documentOptions: DocumentOptions);
            }
            catch (JsonException)
            {
                // Not JSON after all; let the YAML parser try.
            }
        }

        return YamlToJsonNodeConverter.Convert(new StringReader(content));
    }

    private static bool LooksLikeJson(string content)
    {
        foreach (var c in content)
        {
            if (!char.IsWhiteSpace(c))
            {
                return c is '{' or '[';
            }
        }

        return false;
    }
}
