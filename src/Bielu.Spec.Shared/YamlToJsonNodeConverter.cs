using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Bielu.Spec.Shared;

/// <summary>
/// Converts a parsed YAML document into the same <see cref="JsonNode"/> tree a JSON document would
/// produce, so a spec deserializer has exactly one tree-walking implementation regardless of source
/// format — the intent behind ByteBard.AsyncAPI.NET's unified ParseNode abstraction, achieved here by
/// converting into the BCL's own node type instead of a bespoke one.
/// </summary>
/// <remarks>
/// Shared by every spec library in this repository that accepts YAML input (Arazzo, Overlay). The
/// plain-scalar type inference below is subtle enough that it should exist exactly once.
/// </remarks>
public static partial class YamlToJsonNodeConverter
{
    [GeneratedRegex(@"^-?(0|[1-9]\d*)(\.\d+)?([eE][+-]?\d+)?$")]
    private static partial Regex JsonNumberPattern();

    /// <summary>Reads a YAML document from <paramref name="reader"/> and converts it into a <see cref="JsonNode"/> tree.</summary>
    /// <param name="reader">The reader positioned at the start of a YAML document.</param>
    /// <returns>The converted tree, or <see langword="null"/> if the input contained no document.</returns>
    /// <exception cref="YamlException">The input is not valid YAML, or <see cref="YamlAliasGuard"/> refuses its aliases.</exception>
    public static JsonNode? Convert(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        var content = reader.ReadToEnd();
        YamlAliasGuard.ThrowIfUnsafe(content);

        var yamlStream = new YamlStream();
        yamlStream.Load(new StringReader(content));
        return yamlStream.Documents.Count == 0 ? null : ConvertNode(yamlStream.Documents[0].RootNode, new HashSet<YamlNode>(ReferenceEqualityComparer.Instance));
    }

    /// <param name="node">The node to convert.</param>
    /// <param name="ancestors">
    /// The collections currently being converted. An alias may point back at one of them (<c>a: &amp;x [*x]</c>),
    /// which JSON cannot represent and which would otherwise recurse until the stack overflows and the process
    /// dies. Compared by reference, because hashing a cyclic node by value recurses as well.
    /// </param>
    private static JsonNode? ConvertNode(YamlNode node, HashSet<YamlNode> ancestors)
    {
        if (node is YamlScalarNode scalar)
        {
            return ConvertScalar(scalar);
        }

        if (!ancestors.Add(node))
        {
            throw new YamlException(node.Start, node.End, "An alias refers to a node that contains it, which cannot be represented as JSON.");
        }

        JsonNode? converted = node switch
        {
            YamlMappingNode mapping => ConvertMapping(mapping, ancestors),
            YamlSequenceNode sequence => ConvertSequence(sequence, ancestors),
            _ => null,
        };
        ancestors.Remove(node);
        return converted;
    }

    private static JsonObject ConvertMapping(YamlMappingNode mapping, HashSet<YamlNode> ancestors)
    {
        var obj = new JsonObject();
        foreach (var (keyNode, valueNode) in mapping.Children)
        {
            var key = keyNode is YamlScalarNode keyScalar ? keyScalar.Value ?? string.Empty : keyNode.ToString();
            obj[key] = ConvertNode(valueNode, ancestors);
        }

        return obj;
    }

    private static JsonArray ConvertSequence(YamlSequenceNode sequence, HashSet<YamlNode> ancestors)
    {
        var array = new JsonArray();
        foreach (var item in sequence.Children)
        {
            array.Add(ConvertNode(item, ancestors));
        }

        return array;
    }

    private static JsonNode? ConvertScalar(YamlScalarNode scalar)
    {
        var value = scalar.Value;

        // Explicitly quoted/block scalars are unambiguously strings; only plain scalars need type inference.
        if (scalar.Style != ScalarStyle.Plain)
        {
            return JsonValue.Create(value);
        }

        // An *empty* plain scalar is YAML's null — `description:` with nothing after it. Only plain
        // scalars reach here, so an explicitly quoted `""` has already returned above as an empty string,
        // which is a different value and must stay one.
        if (value is null || value.Length == 0 || value == "~" || value.Equals("null", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (bool.TryParse(value, out var boolValue))
        {
            return JsonValue.Create(boolValue);
        }

        if (JsonNumberPattern().IsMatch(value))
        {
            // Route through JsonNode.Parse rather than hand-picking long/double, so the resulting node
            // is JsonElement-backed exactly like a native JSON number would be. A CLR-boxed JsonValue<long>
            // only supports GetValue<T>() for an exact type match, so a document read from YAML would
            // otherwise behave differently than the same document read from JSON when callers ask for
            // GetValue<int>() on what was written as a plain integer.
            return JsonNode.Parse(value);
        }

        return JsonValue.Create(value);
    }
}
