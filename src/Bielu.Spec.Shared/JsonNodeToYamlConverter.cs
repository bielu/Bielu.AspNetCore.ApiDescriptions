using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using YamlDotNet.Serialization;

namespace Bielu.Spec.Shared;

/// <summary>
/// Serializes a <see cref="JsonNode"/> tree as YAML — the inverse of <see cref="YamlToJsonNodeConverter"/>.
/// </summary>
/// <remarks>
/// Needed because tooling that transforms documents does so on a <see cref="JsonNode"/> tree regardless of
/// the source format, so without this a YAML document read in could only ever be written back out as JSON.
/// The tree is projected onto plain dictionaries, lists, and scalars, which YamlDotNet then emits; strings
/// that would otherwise be read back as another type (<c>true</c>, <c>1.0</c>, <c>null</c>) are quoted.
/// </remarks>
public static class JsonNodeToYamlConverter
{
    private static readonly ISerializer Serializer = new SerializerBuilder()
        .WithQuotingNecessaryStrings()
        .Build();

    /// <summary>Serializes <paramref name="node"/> as YAML.</summary>
    /// <param name="node">The tree to serialize. <see langword="null"/> produces an empty document.</param>
    /// <returns>The YAML representation.</returns>
    public static string Serialize(JsonNode? node) => Serializer.Serialize(ToPlainObject(node));

    private static object? ToPlainObject(JsonNode? node) => node switch
    {
        null => null,
        JsonObject obj => obj.ToDictionary(property => property.Key, property => ToPlainObject(property.Value)),
        JsonArray array => array.Select(ToPlainObject).ToList(),
        JsonValue value => ToScalar(value),
        _ => node.ToJsonString(),
    };

    /// <summary>
    /// Unwraps a <see cref="JsonValue"/> to the narrowest CLR type it round-trips through.
    /// </summary>
    /// <remarks>
    /// The value is classified by its JSON kind and read back from its JSON text, not probed with
    /// <c>TryGetValue</c>: a value created in memory (<c>JsonValue.Create(42)</c>, or <c>obj["x"] = 42</c>)
    /// only answers <c>TryGetValue</c> for the exact CLR type it wraps, so an <see cref="int"/> would not
    /// read as a <see cref="long"/> and would be written as the string <c>'42'</c>. Numbers become the
    /// narrowest of <see cref="long"/>, <see cref="decimal"/> and <see cref="double"/> that holds them.
    /// </remarks>
    private static object? ToScalar(JsonValue value)
    {
        switch (value.GetValueKind())
        {
            case JsonValueKind.True:
                return true;
            case JsonValueKind.False:
                return false;
            case JsonValueKind.Null:
                return null;
            case JsonValueKind.Number:
                var number = value.ToJsonString();
                if (long.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer))
                {
                    return integer;
                }

                if (decimal.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var @decimal))
                {
                    return @decimal;
                }

                return double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var floating)
                    ? floating
                    : number;
            case JsonValueKind.String:
                // A value wrapping another CLR type that serializes as a string (a Guid, a DateTime) does not
                // answer TryGetValue<string>, so it is read back from its JSON text instead.
                return value.TryGetValue<string>(out var text)
                    ? text
                    : JsonNode.Parse(value.ToJsonString())!.GetValue<string>();
            default:
                return value.ToJsonString();
        }
    }
}
