using System.Text.Json.Nodes;
using YamlDotNet.Serialization;

namespace Bielu.Spec.Shared;

/// <summary>
/// Serializes a <see cref="JsonNode"/> tree as YAML — the inverse of <see cref="YamlToJsonNodeConverter"/>.
/// </summary>
/// <remarks>
/// Needed because tooling that transforms documents does so on a <see cref="JsonNode"/> tree regardless of
/// the source format, so without this a YAML document read in could only ever be written back out as JSON.
/// The tree is projected onto plain dictionaries, lists, and scalars by <see cref="JsonNodePlainObjectConverter"/>,
/// which YamlDotNet then emits; strings that would otherwise be read back as another type (<c>true</c>, <c>1.0</c>,
/// <c>null</c>) are quoted. Fractions are written as decimals where exact, so <c>3.0</c> stays a float.
/// </remarks>
public static class JsonNodeToYamlConverter
{
    private static readonly ISerializer Serializer = new SerializerBuilder()
        .WithQuotingNecessaryStrings()
        .Build();

    /// <summary>Serializes <paramref name="node"/> as YAML.</summary>
    /// <param name="node">The tree to serialize. <see langword="null"/> produces an empty document.</param>
    /// <returns>The YAML representation.</returns>
    public static string Serialize(JsonNode? node) => Serializer.Serialize(JsonNodePlainObjectConverter.ToPlainObject(node));
}
