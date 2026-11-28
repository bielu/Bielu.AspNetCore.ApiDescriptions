// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bielu.Arazzo.SourceResolvers;

namespace Bielu.Arazzo.Cli.Commands;

/// <summary>
/// Renders what a step's target means to the workflow as one comparable string: the operation or channel, then
/// every local <c>$ref</c> it reaches, so a change to a payload schema under <c>components</c> shows up, with
/// properties sorted, so a regenerated document that only reorders them doesn't.
/// </summary>
/// <remarks>
/// <para>
/// Each referenced definition is written once, numbered in the order it is first reached, and every <c>$ref</c>
/// to it is written as that number. The fingerprint so grows with the document, not with the number of paths
/// through its references, a cycle needs no special case, and renaming a component without changing it changes
/// nothing.
/// </para>
/// <para>
/// Documentation-only keywords (<c>description</c>, <c>summary</c>, <c>title</c>, examples, <c>externalDocs</c>
/// and <c>x-</c> extensions) are left out: rewording a description doesn't change what a step sends or receives.
/// Names chosen by the author, such as property names, and literal values, such as a <c>const</c> or the values
/// of an <c>enum</c>, are kept as they stand, whatever they are called.
/// </para>
/// </remarks>
internal static class StepTargetFingerprint
{
    private const int MaxDepth = 64;

    private static readonly HashSet<string> IgnoredKeys = new(StringComparer.Ordinal)
    {
        "description", "summary", "title", "example", "examples", "externalDocs",
    };

    // Keywords whose members are names chosen by the author, such as schema property names or AsyncAPI message
    // ids, not keywords: a property or message called "description" is data and must not be dropped.
    private static readonly HashSet<string> NameMaps = new(StringComparer.Ordinal)
    {
        "properties", "patternProperties", "$defs", "definitions", "dependentSchemas", "dependencies",
        "messages", "parameters", "callbacks", "encoding", "variables",

        // OAuth flows: scope names to their descriptions, in OpenAPI and AsyncAPI 2 (scopes) and AsyncAPI 3.
        "scopes", "availableScopes",
    };

    private const string Responses = "responses";

    // A $dynamicRef is followed to the anchor it names in its own resource, its initial target in JSON Schema
    // 2020-12. An outer resource's $dynamicAnchor can take its place when validating, so a recursive schema
    // extended that way is compared through the schema it extends.
    private static readonly string[] ReferenceKeywords = ["$ref", "$dynamicRef"];

    private const string Links = "links";

    private const string AdditionalOperations = "additionalOperations";

    // Keywords whose value is data compared as a whole, so nothing in it is a keyword or a reference: JSON Schema
    // values and the property names dependentRequired maps, and the schema names of a discriminator's mapping.
    private static readonly HashSet<string> Literals = new(StringComparer.Ordinal)
    {
        "const", "enum", "default", "dependentRequired", "mapping",
    };

    private const string Security = "security";

    private enum Mode
    {
        /// <summary>An object of the specification or a schema: documentation keywords are left out.</summary>
        Definition,

        /// <summary>A map whose keys are names chosen by the author; its values are definitions.</summary>
        Names,

        /// <summary>
        /// A Responses Object: status codes, among them <c>default</c>, which there is a Response Object rather
        /// than a schema's default value, to definitions. Its <c>x-</c> extensions are left out.
        /// </summary>
        Responses,

        /// <summary>An OpenAPI <c>links</c> map: link names to Link Objects.</summary>
        LinkNames,

        /// <summary>
        /// An OpenAPI Link Object: a definition, except that its <c>parameters</c> and <c>requestBody</c> hold
        /// constants or runtime expressions, which are literals.
        /// </summary>
        Link,

        /// <summary>A literal value, written as it stands.</summary>
        Literal,

        /// <summary>
        /// A <c>security</c> array: a Security Requirement Object, mapping scheme names to scopes, is a literal;
        /// an AsyncAPI 3 Security Scheme Object or a <c>$ref</c> to one is a definition.
        /// </summary>
        Security,
    }

    /// <summary>The fingerprint of <paramref name="target"/>, a node of <paramref name="document"/>.</summary>
    /// <returns>
    /// The fingerprint, and whether it is complete: a definition nested deeper than the traversal limit is cut
    /// short, so two such fingerprints can match although the definitions differ.
    /// </returns>
    public static Result Of(JsonNode? target, JsonNode document)
    {
        var writer = new Writer(document);
        writer.Write(target, 0, Mode.Definition);
        writer.WriteInheritedParameters(target);
        writer.WriteDefinitions();
        return new Result(writer.ToString(), writer.Complete);
    }

    /// <summary>A fingerprint and whether it covers the whole definition.</summary>
    public readonly record struct Result(string Value, bool Complete);

    private sealed class Writer(JsonNode document)
    {
        private readonly StringBuilder _builder = new();
        // Keyed by the definition itself, not the reference's text: "#Item", "#It%65m" and a pointer to the same
        // schema are one definition, and one written in two modes is two.
        private readonly Dictionary<(JsonNode Node, Mode Mode), int> _ids = new(DefinitionComparer.Instance);
        private readonly List<(JsonNode Node, Mode Mode)> _definitions = [];

        // In OpenAPI, a Response's or an Encoding's headers map header names, which may well start with x-, to
        // Header Objects. In AsyncAPI, a message's headers is a schema, whose keywords are filtered as usual.
        private readonly bool _isOpenApi = document is JsonObject root && (root.ContainsKey("openapi") || root.ContainsKey("swagger"));

        public bool Complete { get; private set; } = true;

        public override string ToString() => _builder.ToString();

        public void Write(JsonNode? node, int depth, Mode mode)
        {
            if (depth > MaxDepth)
            {
                Complete = false;
                _builder.Append('…');
                return;
            }

            switch (node)
            {
                case JsonObject obj:
                    _builder.Append('{');
                    var isDefinition = mode is Mode.Definition or Mode.Link;
                    var followed = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var keyword in ReferenceKeywords)
                    {
                        if (isDefinition && Reference(obj, keyword, mode) is { } reference)
                        {
                            // Keywords beside a $ref, such as a JSON Schema 2020-12 maxLength, constrain it too.
                            _builder.Append(Quote(keyword)).Append(':').Append(reference).Append(',');
                            followed.Add(keyword);
                        }
                    }

                    foreach (var (key, value) in obj
                                 .Where(p => isDefinition
                                     ? !IsIgnored(p.Key) && !followed.Contains(p.Key)
                                     : mode != Mode.Responses || !p.Key.StartsWith("x-", StringComparison.Ordinal))
                                 .OrderBy(p => p.Key, StringComparer.Ordinal))
                    {
                        _builder.Append(Quote(key)).Append(':');
                        Write(value, depth + 1, ChildMode(mode, key));
                        _builder.Append(',');
                    }

                    _builder.Append('}');
                    break;
                case JsonArray array:
                    _builder.Append('[');
                    foreach (var item in array)
                    {
                        Write(item, depth + 1, ItemMode(mode, item));
                        _builder.Append(',');
                    }

                    _builder.Append(']');
                    break;
                case null:
                    _builder.Append("null");
                    break;
                default:
                    _builder.Append(node.ToJsonString());
                    break;
            }
        }

        /// <summary>How the value under <paramref name="key"/> of an object written in <paramref name="mode"/> is written.</summary>
        private Mode ChildMode(Mode mode, string key) => mode switch
        {
            Mode.Literal => Mode.Literal,
            Mode.Names or Mode.Responses => Mode.Definition,
            Mode.LinkNames => Mode.Link,
            Mode.Link when key is "parameters" or "requestBody" => Mode.Literal,
            _ when Literals.Contains(key) => Mode.Literal,
            _ when key == Security => Mode.Security,
            _ when _isOpenApi && key == Links => Mode.LinkNames,
            _ when key == Responses => Mode.Responses,
            _ when NameMaps.Contains(key) || (_isOpenApi && key == "headers") => Mode.Names,
            _ => Mode.Definition,
        };

        /// <summary>How an item of an array written in <paramref name="mode"/> is written.</summary>
        private static Mode ItemMode(Mode mode, JsonNode? item) => mode switch
        {
            Mode.Literal => Mode.Literal,
            Mode.Security when item is JsonObject obj && !obj.ContainsKey("$ref") && obj["type"] is not JsonValue => Mode.Literal,
            _ => Mode.Definition,
        };

        /// <summary>
        /// The number standing for the definition <paramref name="obj"/>'s <paramref name="keyword"/> points at,
        /// or <see langword="null"/> when it has none, or one that can't be followed: a reference into another
        /// document or to nothing is then written as it stands.
        /// </summary>
        private string? Reference(JsonObject obj, string keyword, Mode mode)
        {
            if (obj[keyword] is not JsonValue value || !value.TryGetValue<string>(out var reference) || !reference.StartsWith('#'))
            {
                return null;
            }

            // In a JSON Schema resource, one that declares an $id, a fragment is relative to that resource, not
            // to the document, so the same "#/$defs/Value" in two resources means two definitions.
            // Any node: a boolean JSON Schema such as true is a definition too.
            if (Resolve(reference[1..], ResourceOf(obj)) is not { } resolved)
            {
                return null;
            }

            if (!_ids.TryGetValue((resolved, mode), out var id))
            {
                id = _definitions.Count;
                _ids[(resolved, mode)] = id;
                // Written as the reference's context would write it, such as a Link Object reached from links.
                _definitions.Add((resolved, mode));
            }

            return $"\"#{id}\"";
        }

        /// <summary>
        /// The node a local reference's <paramref name="fragment"/> addresses within <paramref name="resource"/>,
        /// or the document when <see langword="null"/>: a JSON Pointer, or a plain name a JSON Schema declares as
        /// its <c>$anchor</c> or <c>$dynamicAnchor</c>.
        /// </summary>
        private JsonNode? Resolve(string fragment, JsonObject? resource)
        {
            // A fragment is URI-encoded: "#It%65m" names the anchor "Item", and "#%2Fdefs%2FItem" is a pointer.
            var decoded = Uri.UnescapeDataString(fragment);

            // "#" in a schema resource is the resource itself, as in a recursive schema.
            if (decoded.Length == 0 && resource is not null)
            {
                return resource;
            }

            if (decoded.Length == 0 || decoded[0] == '/')
            {
                // The pointer helper decodes it itself, so it gets the fragment as written.
                var resolved = JsonDocumentPointer.Evaluate(resource ?? document, fragment);

                // A pointer that addresses nothing in the document is written as it stands, as validate reports it.
                // Within a schema resource it may be meant relative to the document instead: it can't be followed
                // either way, so the fingerprint can't vouch for what it points at.
                if (resolved is null && resource is not null)
                {
                    Complete = false;
                }

                return resolved;
            }

            var anchors = new List<JsonObject>();
            FindAnchors(resource ?? document, decoded, anchors, resource ?? document);
            if (anchors.Count == 1)
            {
                return anchors[0];
            }

            // Not found, or declared twice in one resource: the definition behind the reference can't be followed,
            // so the fingerprint can't vouch it is unchanged.
            Complete = false;
            return null;
        }

        /// <summary>Compares definitions by identity, as two equal-looking schemas are still two definitions.</summary>
        private sealed class DefinitionComparer : IEqualityComparer<(JsonNode Node, Mode Mode)>
        {
            public static readonly DefinitionComparer Instance = new();

            public bool Equals((JsonNode Node, Mode Mode) x, (JsonNode Node, Mode Mode) y) =>
                ReferenceEquals(x.Node, y.Node) && x.Mode == y.Mode;

            public int GetHashCode((JsonNode Node, Mode Mode) obj) =>
                HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj.Node), obj.Mode);
        }

        /// <summary>The closest schema resource, one that declares an <c>$id</c>, that <paramref name="node"/> is in.</summary>
        private static JsonObject? ResourceOf(JsonNode node)
        {
            for (var current = node; current is not null; current = current.Parent)
            {
                if (current is JsonObject obj && obj["$id"] is JsonValue id && id.TryGetValue<string>(out _))
                {
                    return obj;
                }
            }

            return null;
        }

        /// <summary>
        /// Adds the schemas under <paramref name="node"/> that declare the anchor <paramref name="name"/>, skipping
        /// data that only looks like a schema, such as an example or a const, and resources nested in
        /// <paramref name="resource"/>, whose anchors are their own.
        /// </summary>
        private static void FindAnchors(JsonNode? node, string name, List<JsonObject> anchors, JsonNode resource)
        {
            switch (node)
            {
                case JsonObject obj:
                    if (!ReferenceEquals(obj, resource) && obj.ContainsKey("$id"))
                    {
                        return;
                    }

                    if (IsAnchor(obj, "$anchor", name) || IsAnchor(obj, "$dynamicAnchor", name))
                    {
                        anchors.Add(obj);
                    }

                    foreach (var (key, value) in obj)
                    {
                        if (!IsIgnored(key) && !Literals.Contains(key))
                        {
                            FindAnchors(value, name, anchors, resource);
                        }
                    }

                    break;
                case JsonArray array:
                    foreach (var item in array)
                    {
                        FindAnchors(item, name, anchors, resource);
                    }

                    break;
            }
        }

        private static bool IsAnchor(JsonObject obj, string keyword, string name) =>
            obj[keyword] is JsonValue value && value.TryGetValue<string>(out var anchor) && anchor == name;

        /// <summary>
        /// For an OpenAPI operation, the parameters of its Path Item that it doesn't override by name and location:
        /// they apply to the operation as much as its own.
        /// </summary>
        public void WriteInheritedParameters(JsonNode? target)
        {
            if (!_isOpenApi || target is not JsonObject operation || operation.Parent is not JsonObject parent)
            {
                return;
            }

            // An OpenAPI 3.2 additionalOperations entry sits one level deeper than an HTTP method.
            var pathItem = parent.Parent is JsonObject grandparent && parent.GetPropertyName() == AdditionalOperations
                ? grandparent
                : parent;
            if (pathItem?["parameters"] is not JsonArray inherited)
            {
                return;
            }

            var own = (operation["parameters"] as JsonArray ?? [])
                .Select(Key)
                .Where(key => key is not null)
                .ToHashSet();
            var applicable = inherited.Where(parameter => Key(parameter) is not { } key || !own.Contains(key)).ToList();
            if (applicable.Count == 0)
            {
                return;
            }

            _builder.Append("\ninherited parameters=[");
            foreach (var parameter in applicable)
            {
                Write(parameter, 1, Mode.Definition);
                _builder.Append(',');
            }

            _builder.Append(']');
        }

        private (string Name, string In)? Key(JsonNode? parameter) =>
            parameter is JsonObject obj && JsonDocumentPointer.FollowLocalReferences(document, obj) is { } resolved &&
            resolved["name"] is JsonValue name && name.TryGetValue<string>(out var n) &&
            resolved["in"] is JsonValue location && location.TryGetValue<string>(out var l)
                ? (n, l)
                : null;

        /// <summary>Each referenced definition, once; writing one can reach more, which are appended in turn.</summary>
        public void WriteDefinitions()
        {
            for (var i = 0; i < _definitions.Count; i++)
            {
                _builder.Append("\n#").Append(i).Append('=');
                Write(_definitions[i].Node, 0, _definitions[i].Mode);
            }
        }
    }

    private static string Quote(string value) => $"\"{JsonEncodedText.Encode(value, JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"";

    private static bool IsIgnored(string key) => IgnoredKeys.Contains(key) || key.StartsWith("x-", StringComparison.Ordinal);
}
