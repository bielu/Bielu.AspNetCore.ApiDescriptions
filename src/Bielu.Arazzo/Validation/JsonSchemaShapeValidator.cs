using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Bielu.Arazzo.Validation;

/// <summary>
/// Checks that a node is a well-formed JSON Schema: every keyword it knows has a value of the right kind. Arazzo
/// inputs are JSON Schema 2020-12 unless they name another dialect in <c>$schema</c>. Unknown keywords are allowed,
/// as JSON Schema treats them as annotations, and references are not resolved.
/// </summary>
internal static class JsonSchemaShapeValidator
{
    private enum Dialect
    {
        Draft202012,

        Draft201909,

        /// <summary>Draft 6 or 7, which take the same values for every keyword checked here.</summary>
        Draft6Or7,

        Draft4,

        /// <summary>A dialect of someone's own, whose keywords can mean anything.</summary>
        Custom,
    }

    private static readonly HashSet<string> TypeNames = new(StringComparer.Ordinal)
    {
        "array", "boolean", "integer", "null", "number", "object", "string",
    };

    private static readonly Regex AnchorPattern = new("^[A-Za-z_][-A-Za-z0-9._]*$", RegexOptions.CultureInvariant);

    private static readonly Regex AnchorPattern201909 = new("^[A-Za-z][-A-Za-z0-9.:_]*$", RegexOptions.CultureInvariant);

    /// <summary>Finds the first problem of a schema.</summary>
    /// <param name="schema">The schema to check, as parsed from JSON: a node built in code can hold values of any .NET type.</param>
    /// <returns>A description of the problem, or <see langword="null"/> when the schema is well-formed.</returns>
    public static string? FindProblem(JsonNode? schema) => FindProblem(schema, string.Empty, Dialect.Draft202012);

    private static string? FindProblem(JsonNode? schema, string path, Dialect dialect)
    {
        var kind = KindOf(schema);
        if (kind is JsonValueKind.True or JsonValueKind.False)
        {
            return null;
        }

        if (schema is not JsonObject keywords)
        {
            return Problem(path, $"a schema must be an object or a boolean, found {kind}");
        }

        if (keywords.TryGetPropertyValue("$schema", out var declared))
        {
            if (KindOf(declared) != JsonValueKind.String)
            {
                return Problem($"{path}/$schema", "must be a string");
            }

            dialect = DialectOf(declared!.GetValue<string>());
        }

        if (dialect == Dialect.Custom)
        {
            return null;
        }

        foreach (var (keyword, value) in keywords)
        {
            if (FindKeywordProblem(keyword, value, $"{path}/{Escape(keyword)}", dialect) is { } problem)
            {
                return problem;
            }
        }

        return null;
    }

    private static string? FindKeywordProblem(string keyword, JsonNode? value, string path, Dialect dialect)
    {
        switch (keyword)
        {
            case "type":
                return FindTypeProblem(value, path);

            case "$ref" or "$dynamicRef" or "$comment" or "title" or "description" or "format"
                or "contentEncoding" or "contentMediaType":
                return Expect(value, path, JsonValueKind.String, "a string");

            case "$id":
                return Expect(value, path, JsonValueKind.String, "a string")
                    ?? (dialect == Dialect.Draft202012 && value!.GetValue<string>().IndexOf('#') is var hash and >= 0
                        && hash < value.GetValue<string>().Length - 1
                            ? Problem(path, "must not have a fragment")
                            : null);

            // Drafts that don't define these treat them as any other unknown keyword.
            case "$anchor" when dialect is Dialect.Draft6Or7 or Dialect.Draft4:
            case "$dynamicAnchor" when dialect != Dialect.Draft202012:
                return null;

            case "$anchor" or "$dynamicAnchor":
                return Expect(value, path, JsonValueKind.String, "a string")
                    ?? ((dialect == Dialect.Draft201909 ? AnchorPattern201909 : AnchorPattern).IsMatch(value!.GetValue<string>())
                        ? null
                        : Problem(path, $"'{value.GetValue<string>()}' is not a valid anchor name"));

            case "pattern":
                return Expect(value, path, JsonValueKind.String, "a string")
                    ?? FindPatternProblem(value!.GetValue<string>(), path);

            case "uniqueItems" or "deprecated" or "readOnly" or "writeOnly":
                return IsBoolean(value) ? null : Problem(path, $"must be a boolean, found {KindOf(value)}");

            // Draft 4 writes these two as booleans next to minimum and maximum.
            case "exclusiveMinimum" or "exclusiveMaximum" when dialect == Dialect.Draft4:
                return IsBoolean(value) ? null : Problem(path, $"must be a boolean in draft 4, found {KindOf(value)}");

            case "minimum" or "maximum" or "exclusiveMinimum" or "exclusiveMaximum" or "multipleOf":
                return Expect(value, path, JsonValueKind.Number, "a number");

            case "minLength" or "maxLength" or "minItems" or "maxItems" or "minProperties" or "maxProperties"
                or "minContains" or "maxContains":
                return Expect(value, path, JsonValueKind.Number, "a number")
                    ?? (IsNonNegativeInteger(value!) ? null : Problem(path, $"must be a non-negative integer, found {value!.ToJsonString()}"));

            case "enum" or "examples":
                return Expect(value, path, JsonValueKind.Array, "an array");

            case "required":
                return FindStringArrayProblem(value, path);

            case "allOf" or "anyOf" or "oneOf":
                return value is JsonArray { Count: 0 }
                    ? Problem(path, "must have at least one schema")
                    : FindSchemaArrayProblem(value, path, dialect);

            case "prefixItems":
                return FindSchemaArrayProblem(value, path, dialect);

            // Before 2020-12, an array of schemas here is what prefixItems is now.
            case "items" when dialect != Dialect.Draft202012 && value is JsonArray:
                return FindSchemaArrayProblem(value, path, dialect);

            case "items" or "additionalItems" or "contains" or "not" or "if" or "then" or "else"
                or "additionalProperties" or "propertyNames" or "unevaluatedItems" or "unevaluatedProperties"
                or "contentSchema":
                return FindProblem(value, path, dialect);

            case "properties" or "$defs" or "definitions" or "dependentSchemas":
                return FindMapProblem(value, path, (_, entry, entryPath) => FindProblem(entry, entryPath, dialect));

            case "patternProperties":
                return FindMapProblem(value, path, (name, entry, entryPath) =>
                    FindPatternProblem(name, entryPath) ?? FindProblem(entry, entryPath, dialect));

            case "dependentRequired":
                return FindMapProblem(value, path, (_, entry, entryPath) => FindStringArrayProblem(entry, entryPath));

            case "dependencies":
                return FindMapProblem(value, path, (_, entry, entryPath) =>
                    entry is JsonArray ? FindStringArrayProblem(entry, entryPath) : FindProblem(entry, entryPath, dialect));

            default:
                return null;
        }
    }

    private static string? FindTypeProblem(JsonNode? value, string path)
    {
        if (value is not JsonArray types)
        {
            return KindOf(value) == JsonValueKind.String
                ? FindTypeNameProblem(value!, path)
                : Problem(path, $"must be a string or an array of strings, found {KindOf(value)}");
        }

        return FindStringArrayProblem(types, path)
            ?? types.Select(type => FindTypeNameProblem(type!, path)).FirstOrDefault(problem => problem is not null);
    }

    private static string? FindTypeNameProblem(JsonNode type, string path)
        => TypeNames.Contains(type.GetValue<string>()) ? null : Problem(path, $"'{type.GetValue<string>()}' is not a JSON Schema type");

    private static string? FindPatternProblem(string pattern, string path)
    {
        try
        {
            _ = new Regex(pattern);
            return null;
        }
        catch (ArgumentException ex)
        {
            return Problem(path, $"is not a valid regular expression: {ex.Message}");
        }
    }

    private static string? FindStringArrayProblem(JsonNode? value, string path)
        => value is JsonArray items && items.All(item => KindOf(item) == JsonValueKind.String)
            ? null
            : Problem(path, "must be an array of strings");

    private static string? FindSchemaArrayProblem(JsonNode? value, string path, Dialect dialect)
        => value is JsonArray schemas
            ? schemas.Select((schema, index) => FindProblem(schema, $"{path}/{index.ToString(CultureInfo.InvariantCulture)}", dialect))
                .FirstOrDefault(problem => problem is not null)
            : Problem(path, $"must be an array of schemas, found {KindOf(value)}");

    private static string? FindMapProblem(JsonNode? value, string path, Func<string, JsonNode?, string, string?> findEntryProblem)
        => value is JsonObject entries
            ? entries.Select(entry => findEntryProblem(entry.Key, entry.Value, $"{path}/{Escape(entry.Key)}"))
                .FirstOrDefault(problem => problem is not null)
            : Problem(path, $"must be an object, found {KindOf(value)}");

    private static string? Expect(JsonNode? value, string path, JsonValueKind expected, string description)
        => KindOf(value) == expected ? null : Problem(path, $"must be {description}, found {KindOf(value)}");

    private static bool IsBoolean(JsonNode? value) => KindOf(value) is JsonValueKind.True or JsonValueKind.False;

    private static bool IsNonNegativeInteger(JsonNode value)
        => double.TryParse(value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            && number >= 0
            && Math.Floor(number) == number;

    private static Dialect DialectOf(string schemaUri)
        => schemaUri.TrimEnd('#') switch
        {
            "https://json-schema.org/draft/2020-12/schema" => Dialect.Draft202012,
            "https://json-schema.org/draft/2019-09/schema" => Dialect.Draft201909,
            "http://json-schema.org/draft-07/schema" or "http://json-schema.org/draft-06/schema" => Dialect.Draft6Or7,
            "http://json-schema.org/draft-04/schema" => Dialect.Draft4,
            _ => Dialect.Custom,
        };

    private static JsonValueKind KindOf(JsonNode? node) => node?.GetValueKind() ?? JsonValueKind.Null;

    private static string Escape(string segment) => segment.Replace("~", "~0").Replace("/", "~1");

    private static string Problem(string path, string message) => path.Length == 0 ? $"{message}." : $"'{path}' {message}.";
}
