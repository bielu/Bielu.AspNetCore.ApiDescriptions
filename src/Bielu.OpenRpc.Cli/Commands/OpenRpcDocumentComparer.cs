using System.Text.Json.Nodes;
using Bielu.Cli.Shared.Diff;
using Bielu.OpenRpc.Models;
using Bielu.OpenRpc.Readers;
using Bielu.OpenRpc.Writers;

namespace Bielu.OpenRpc.Cli.Commands;

/// <summary>
/// Compares two OpenRPC documents the way a client sees the change: what it can no longer call, must now send, or
/// can no longer rely on getting back is breaking; additions and deprecations are not.
/// </summary>
internal sealed class OpenRpcDocumentComparer
{
    /// <summary>Keywords that describe a schema without changing what it accepts.</summary>
    private static readonly HashSet<string> AnnotationKeywords =
        ["description", "title", "examples", "example", "$comment", "deprecated", "readOnly", "writeOnly"];

    /// <summary>Keywords whose value is a literal, which a schema comparison must not look into.</summary>
    private static readonly HashSet<string> LiteralKeywords = ["enum", "const", "default"];

    /// <summary>Keywords whose object value maps names to schemas, so the keys are not keywords.</summary>
    private static readonly HashSet<string> SchemaMaps = ["properties", "patternProperties", "definitions", "$defs", "dependencies"];

    private readonly List<string> _warnings = [];

    /// <summary>
    /// What the last <see cref="Compare"/> could not compare, such as a method given as a reference that does not
    /// resolve within its document.
    /// </summary>
    public IReadOnlyList<string> Warnings => _warnings;

    public IReadOnlyList<DocumentChange> Compare(OpenRpcDocument @base, OpenRpcDocument head)
    {
        ArgumentNullException.ThrowIfNull(@base);
        ArgumentNullException.ThrowIfNull(head);

        _warnings.Clear();
        var changes = new List<DocumentChange>();
        CompareMethods(@base, head, changes);
        CompareSchemas(@base.Components?.Schemas, head.Components?.Schemas, changes);
        return changes;
    }

    private void CompareMethods(OpenRpcDocument @base, OpenRpcDocument head, List<DocumentChange> changes)
    {
        var baseMethods = Methods(@base, "base");
        var headMethods = Methods(head, "head");

        foreach (var (name, method) in baseMethods)
        {
            if (!headMethods.TryGetValue(name, out var headMethod))
            {
                changes.Add(new DocumentChange($"methods/{name}", $"Method '{name}' was removed.", ChangeSeverity.Breaking));
                continue;
            }

            CompareMethod(name, method, @base, headMethod, head, changes);
        }

        foreach (var name in headMethods.Keys.Where(name => !baseMethods.ContainsKey(name)))
        {
            changes.Add(new DocumentChange($"methods/{name}", $"Method '{name}' was added.", ChangeSeverity.NonBreaking));
        }
    }

    private static void CompareMethod(string name, OpenRpcMethod @base, OpenRpcDocument baseDocument, OpenRpcMethod head, OpenRpcDocument headDocument, List<DocumentChange> changes)
    {
        var path = $"methods/{name}";
        var baseStructure = @base.ParamStructure ?? OpenRpcParamStructure.Either;
        var headStructure = head.ParamStructure ?? OpenRpcParamStructure.Either;
        if (baseStructure != headStructure)
        {
            // Accepting both forms again is a widening; any other change makes some client's call invalid.
            changes.Add(new DocumentChange($"{path}/paramStructure",
                $"Method '{name}' paramStructure changed from '{baseStructure.ToSpecString()}' to '{headStructure.ToSpecString()}'.",
                headStructure == OpenRpcParamStructure.Either ? ChangeSeverity.NonBreaking : ChangeSeverity.Breaking));
        }

        CompareParams(name, Resolve(@base.Params, baseDocument), Resolve(head.Params, headDocument), baseStructure, headStructure, changes);
        CompareResult(name, @base.Result, baseDocument, head.Result, headDocument, changes);
        CompareErrors(name, @base.Errors, baseDocument, head.Errors, headDocument, changes);

        if ((@base.Deprecated ?? false) != (head.Deprecated ?? false))
        {
            changes.Add(new DocumentChange(path, $"Method '{name}' was {(head.Deprecated == true ? "deprecated" : "un-deprecated")}.", ChangeSeverity.NonBreaking));
        }
    }

    private static void CompareParams(string method, List<OpenRpcContentDescriptor> @base, List<OpenRpcContentDescriptor> head, OpenRpcParamStructure baseStructure, OpenRpcParamStructure headStructure, List<DocumentChange> changes)
    {
        var baseByName = @base.GroupBy(p => p.Name).ToDictionary(g => g.Key, g => g.First());
        var headByName = head.GroupBy(p => p.Name).ToDictionary(g => g.Key, g => g.First());
        var paramPath = (string param) => $"methods/{method}/params/{param}";

        foreach (var (name, param) in baseByName)
        {
            if (!headByName.TryGetValue(name, out var headParam))
            {
                changes.Add(new DocumentChange(paramPath(name), $"Param '{name}' of method '{method}' was removed.", ChangeSeverity.Breaking));
                continue;
            }

            if (param.Required != true && headParam.Required == true)
            {
                changes.Add(new DocumentChange(paramPath(name), $"Param '{name}' of method '{method}' became required.", ChangeSeverity.Breaking));
            }
            else if (param.Required == true && headParam.Required != true)
            {
                changes.Add(new DocumentChange(paramPath(name), $"Param '{name}' of method '{method}' became optional.", ChangeSeverity.NonBreaking));
            }

            if (!SchemaEquals(param.Schema, headParam.Schema))
            {
                changes.Add(new DocumentChange($"{paramPath(name)}/schema", $"Schema of param '{name}' of method '{method}' changed.", ChangeSeverity.Breaking));
            }
        }

        foreach (var (name, param) in headByName.Where(p => !baseByName.ContainsKey(p.Key)))
        {
            changes.Add(new DocumentChange(paramPath(name),
                $"Param '{name}' was added to method '{method}'{(param.Required == true ? " as required" : string.Empty)}.",
                param.Required == true ? ChangeSeverity.Breaking : ChangeSeverity.NonBreaking));
        }

        // Order only matters to by-position calls: ones the base allowed and the head still allows. A by-name base has
        // no by-position callers to break, and a by-name head rejects them anyway (reported as a paramStructure change).
        if (baseStructure == OpenRpcParamStructure.ByName || headStructure == OpenRpcParamStructure.ByName)
        {
            return;
        }

        // By position, a param is identified by where it is, so order matters beyond names.
        var common = head.Select(p => p.Name).Where(baseByName.ContainsKey).ToList();
        if (!common.SequenceEqual(@base.Select(p => p.Name).Where(headByName.ContainsKey)))
        {
            changes.Add(new DocumentChange($"methods/{method}/params", $"Params of method '{method}' were reordered, which changes what a by-position call means.", ChangeSeverity.Breaking));
        }
        else if (InsertedBeforeExisting(head, baseByName))
        {
            changes.Add(new DocumentChange($"methods/{method}/params", $"A param was added to method '{method}' before existing ones, which shifts what a by-position call means.", ChangeSeverity.Breaking));
        }
    }

    /// <summary>Whether a param that is new in <paramref name="head"/> comes before one that was already there.</summary>
    private static bool InsertedBeforeExisting(List<OpenRpcContentDescriptor> head, Dictionary<string, OpenRpcContentDescriptor> baseByName)
    {
        var lastExisting = head.FindLastIndex(p => baseByName.ContainsKey(p.Name));
        return head.Take(Math.Max(lastExisting, 0)).Any(p => !baseByName.ContainsKey(p.Name));
    }

    private static void CompareResult(string method, OpenRpcReferenceable<OpenRpcContentDescriptor>? @base, OpenRpcDocument baseDocument, OpenRpcReferenceable<OpenRpcContentDescriptor>? head, OpenRpcDocument headDocument, List<DocumentChange> changes)
    {
        var baseResult = @base is null ? null : Resolve(@base, baseDocument);
        var headResult = head is null ? null : Resolve(head, headDocument);
        var path = $"methods/{method}/result";

        if (baseResult is not null && headResult is null)
        {
            changes.Add(new DocumentChange(path, $"Method '{method}' no longer has a result: it can only be called as a notification.", ChangeSeverity.Breaking));
        }
        else if (baseResult is null && headResult is not null)
        {
            changes.Add(new DocumentChange(path, $"Method '{method}' now has a result.", ChangeSeverity.NonBreaking));
        }
        else if (baseResult is not null && headResult is not null && !SchemaEquals(baseResult.Schema, headResult.Schema))
        {
            changes.Add(new DocumentChange($"{path}/schema", $"Result schema of method '{method}' changed.", ChangeSeverity.Breaking));
        }
    }

    private static void CompareErrors(string method, IList<OpenRpcReferenceable<OpenRpcError>>? @base, OpenRpcDocument baseDocument, IList<OpenRpcReferenceable<OpenRpcError>>? head, OpenRpcDocument headDocument, List<DocumentChange> changes)
    {
        var baseCodes = (@base ?? []).Select(e => Resolve(e, baseDocument)).OfType<OpenRpcError>().Select(e => e.Code).ToHashSet();
        var headCodes = (head ?? []).Select(e => Resolve(e, headDocument)).OfType<OpenRpcError>().Select(e => e.Code).ToHashSet();

        foreach (var code in baseCodes.Except(headCodes).Order())
        {
            changes.Add(new DocumentChange($"methods/{method}/errors/{code}", $"Error {code} of method '{method}' is no longer documented.", ChangeSeverity.NonBreaking));
        }

        foreach (var code in headCodes.Except(baseCodes).Order())
        {
            changes.Add(new DocumentChange($"methods/{method}/errors/{code}", $"Error {code} was added to method '{method}'.", ChangeSeverity.NonBreaking));
        }
    }

    private static void CompareSchemas(IDictionary<string, JsonNode?>? @base, IDictionary<string, JsonNode?>? head, List<DocumentChange> changes)
    {
        @base ??= new Dictionary<string, JsonNode?>();
        head ??= new Dictionary<string, JsonNode?>();

        foreach (var (name, schema) in @base)
        {
            if (!head.TryGetValue(name, out var headSchema))
            {
                changes.Add(new DocumentChange($"components/schemas/{name}", $"Schema '{name}' was removed.", ChangeSeverity.Breaking));
            }
            else if (!SchemaEquals(schema, headSchema))
            {
                changes.Add(new DocumentChange($"components/schemas/{name}", $"Schema '{name}' changed.", ChangeSeverity.Breaking));
            }
        }

        foreach (var name in head.Keys.Where(name => !@base.ContainsKey(name)))
        {
            changes.Add(new DocumentChange($"components/schemas/{name}", $"Schema '{name}' was added.", ChangeSeverity.NonBreaking));
        }
    }

    /// <summary>
    /// The methods of <paramref name="document"/> by name. An entry given as a reference is resolved within the
    /// document, following references that point at other references; one that does not resolve to a Method Object
    /// (an external reference, say) is reported in <see cref="Warnings"/> instead of being compared.
    /// </summary>
    private Dictionary<string, OpenRpcMethod> Methods(OpenRpcDocument document, string which)
    {
        var methods = new Dictionary<string, OpenRpcMethod>(StringComparer.Ordinal);
        JsonNode? root = null;
        for (var i = 0; i < document.Methods.Count; i++)
        {
            var entry = document.Methods[i];
            if (entry.Value is { } inline)
            {
                methods[inline.Name] = inline;
                continue;
            }

            if (entry.Reference is not { } reference)
            {
                continue;
            }

            root ??= JsonNode.Parse(OpenRpcJsonWriter.Write(document));
            if (ResolveMethod(root, reference.Ref) is { } resolved)
            {
                methods[resolved.Name] = resolved;
            }
            else
            {
                _warnings.Add($"The {which} document's methods/{i} reference '{reference.Ref}' does not resolve to a Method Object in the document, so that method was not compared.");
            }
        }

        return methods;
    }

    /// <summary>The Method Object an internal reference points at, read with the document reader so every field is kept.</summary>
    private static OpenRpcMethod? ResolveMethod(JsonNode? root, string reference)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var target = (JsonNode?)null;
        var next = reference;
        while (next is not null)
        {
            if (!next.StartsWith('#') || !visited.Add(next) || ResolvePointer(root, next) is not JsonObject obj)
            {
                return null;
            }

            target = obj;
            next = obj["$ref"] is JsonValue value && value.TryGetValue<string>(out var nested) ? nested : null;
        }

        // The reader reads whole documents, so the method is wrapped in the smallest one. References inside it, such
        // as a param's, are resolved against the real document by the comparison.
        var wrapper = new JsonObject
        {
            ["openrpc"] = root?["openrpc"]?.DeepClone(),
            ["info"] = new JsonObject { ["title"] = "", ["version"] = "" },
            ["methods"] = new JsonArray(target!.DeepClone()),
        };
        var result = OpenRpcStringReader.Read(wrapper.ToJsonString());
        return result.HasErrors ? null : result.Document?.Methods.FirstOrDefault()?.Value;
    }

    /// <summary>The node a <c>#/...</c> JSON Pointer reference points at, or <see langword="null"/> when there is none.</summary>
    private static JsonNode? ResolvePointer(JsonNode? root, string reference)
    {
        var pointer = Uri.UnescapeDataString(reference[1..]);
        if (pointer.Length == 0)
        {
            return root;
        }

        if (!pointer.StartsWith('/'))
        {
            return null;
        }

        var node = root;
        foreach (var token in pointer[1..].Split('/').Select(t => t.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal)))
        {
            node = node switch
            {
                JsonObject obj => obj.TryGetPropertyValue(token, out var child) ? child : null,
                JsonArray array when int.TryParse(token, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index) && index < array.Count => array[index],
                _ => null,
            };
            if (node is null)
            {
                return null;
            }
        }

        return node;
    }

    private static List<OpenRpcContentDescriptor> Resolve(IList<OpenRpcReferenceable<OpenRpcContentDescriptor>> items, OpenRpcDocument document) =>
        [.. items.Select(item => Resolve(item, document)).OfType<OpenRpcContentDescriptor>()];

    private static OpenRpcContentDescriptor? Resolve(OpenRpcReferenceable<OpenRpcContentDescriptor> item, OpenRpcDocument document) =>
        item.Value ?? Lookup(item.Reference, "contentDescriptors", document.Components?.ContentDescriptors);

    private static OpenRpcError? Resolve(OpenRpcReferenceable<OpenRpcError> item, OpenRpcDocument document) =>
        item.Value ?? Lookup(item.Reference, "errors", document.Components?.Errors);

    /// <summary>The component a <c>#/components/{section}/{name}</c> reference points at; references elsewhere are not followed.</summary>
    private static T? Lookup<T>(OpenRpcReference? reference, string section, IDictionary<string, T>? components)
        where T : class
    {
        var prefix = $"#/components/{section}/";
        if (reference is null || components is null || !reference.Ref.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var key = Uri.UnescapeDataString(reference.Ref[prefix.Length..]).Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
        return components.TryGetValue(key, out var component) ? component : null;
    }

    /// <summary>Whether two schemas accept the same values, ignoring annotations such as descriptions.</summary>
    internal static bool SchemaEquals(JsonNode? a, JsonNode? b) => JsonNode.DeepEquals(Normalize(a, inSchemaMap: false), Normalize(b, inSchemaMap: false));

    private static JsonNode? Normalize(JsonNode? node, bool inSchemaMap)
    {
        switch (node)
        {
            case JsonObject obj:
                var result = new JsonObject();
                foreach (var (key, value) in obj)
                {
                    // In a map of schemas the keys are names, so a property called "description" must stay.
                    if (!inSchemaMap && AnnotationKeywords.Contains(key))
                    {
                        continue;
                    }

                    // The values of enum, const and default are data, whatever their keys look like.
                    result[key] = !inSchemaMap && LiteralKeywords.Contains(key)
                        ? value?.DeepClone()
                        : Normalize(value, inSchemaMap: !inSchemaMap && SchemaMaps.Contains(key));
                }

                return result;
            case JsonArray array:
                return new JsonArray([.. array.Select(item => Normalize(item, inSchemaMap: false))]);
            default:
                return node?.DeepClone();
        }
    }
}
