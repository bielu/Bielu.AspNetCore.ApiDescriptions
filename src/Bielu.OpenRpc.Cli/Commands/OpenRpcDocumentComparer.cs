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
    private static readonly HashSet<string> SchemaMaps = ["properties", "patternProperties", "definitions", "$defs", "dependentSchemas", "dependencies"];

    private readonly List<string> _warnings = [];
    private readonly List<UnresolvedReference> _unresolved = [];

    /// <summary>
    /// What the last <see cref="Compare"/> could not compare, such as a method, param, result or error given as a
    /// reference that does not resolve within its document.
    /// </summary>
    public IReadOnlyList<string> Warnings => _warnings;

    /// <summary>
    /// The references the last <see cref="Compare"/> could not follow. When there are any, the comparison is
    /// incomplete: what they point at may have changed without a change being reported.
    /// </summary>
    public IReadOnlyList<UnresolvedReference> UnresolvedReferences => _unresolved;

    public IReadOnlyList<DocumentChange> Compare(OpenRpcDocument @base, OpenRpcDocument head)
    {
        ArgumentNullException.ThrowIfNull(@base);
        ArgumentNullException.ThrowIfNull(head);

        _warnings.Clear();
        _unresolved.Clear();
        var baseSide = new Side("base", @base);
        var headSide = new Side("head", head);
        var changes = new List<DocumentChange>();
        CompareMethods(baseSide, headSide, changes);
        CompareSchemas(baseSide, headSide, changes);
        return changes;
    }

    private void CompareMethods(Side @base, Side head, List<DocumentChange> changes)
    {
        var (baseMethods, baseIncomplete) = Methods(@base);
        var (headMethods, headIncomplete) = Methods(head);

        foreach (var (name, method) in baseMethods)
        {
            if (headMethods.TryGetValue(name, out var headMethod))
            {
                CompareMethod(name, method, @base, headMethod, head, changes);
            }
            else if (headIncomplete)
            {
                // The method may be behind one of the head's unresolved references, so it is not known to be gone.
                _warnings.Add($"Method '{name}' is not in the head document, but may be behind one of its unresolved method references, so it is not reported as removed.");
            }
            else
            {
                changes.Add(new DocumentChange($"methods/{name}", $"Method '{name}' was removed.", ChangeSeverity.Breaking));
            }
        }

        foreach (var name in headMethods.Keys.Where(name => !baseMethods.ContainsKey(name)))
        {
            if (baseIncomplete)
            {
                _warnings.Add($"Method '{name}' is not in the base document, but may be behind one of its unresolved method references, so it is not reported as added.");
            }
            else
            {
                changes.Add(new DocumentChange($"methods/{name}", $"Method '{name}' was added.", ChangeSeverity.NonBreaking));
            }
        }
    }

    private void CompareMethod(string name, OpenRpcMethod @base, Side baseSide, OpenRpcMethod head, Side headSide, List<DocumentChange> changes)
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

        // A param that cannot be resolved leaves a hole whose name, schema and position are unknown, so comparing the
        // rest would report it as removed or added, or call the order changed. None of the params are compared then.
        var baseParams = ResolveParams(name, @base.Params, baseSide);
        var headParams = ResolveParams(name, head.Params, headSide);
        if (baseParams is not null && headParams is not null)
        {
            CompareParams(name, baseParams, baseSide, headParams, headSide, baseStructure, headStructure, changes);
        }

        CompareResult(name, @base.Result, baseSide, head.Result, headSide, changes);
        CompareErrors(name, @base.Errors, baseSide, head.Errors, headSide, changes);

        if ((@base.Deprecated ?? false) != (head.Deprecated ?? false))
        {
            changes.Add(new DocumentChange(path, $"Method '{name}' was {(head.Deprecated == true ? "deprecated" : "un-deprecated")}.", ChangeSeverity.NonBreaking));
        }
    }

    /// <summary>The params of a method, or <see langword="null"/> when any of them is a reference that does not resolve.</summary>
    private List<OpenRpcContentDescriptor>? ResolveParams(string method, IList<OpenRpcReferenceable<OpenRpcContentDescriptor>> items, Side side)
    {
        var resolved = new List<OpenRpcContentDescriptor>(items.Count);
        var complete = true;
        for (var i = 0; i < items.Count; i++)
        {
            if (TryResolve(items[i], side, $"methods/{method}/params/{i}", $"the params of method '{method}' were not compared", out var param))
            {
                resolved.Add(param!);
            }
            else
            {
                complete = false;
            }
        }

        return complete ? resolved : null;
    }

    private void CompareParams(string method, List<OpenRpcContentDescriptor> @base, Side baseSide, List<OpenRpcContentDescriptor> head, Side headSide, OpenRpcParamStructure baseStructure, OpenRpcParamStructure headStructure, List<DocumentChange> changes)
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

            CompareSchema(param.Schema, baseSide, headParam.Schema, headSide, $"{paramPath(name)}/schema", $"Schema of param '{name}' of method '{method}' changed.", changes);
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

    private void CompareResult(string method, OpenRpcReferenceable<OpenRpcContentDescriptor>? @base, Side baseSide, OpenRpcReferenceable<OpenRpcContentDescriptor>? head, Side headSide, List<DocumentChange> changes)
    {
        var path = $"methods/{method}/result";
        var consequence = $"the result of method '{method}' was not compared";
        OpenRpcContentDescriptor? baseResult = null;
        OpenRpcContentDescriptor? headResult = null;

        // An unresolved result is neither there nor gone: comparing it as missing would report a bogus change.
        var baseResolved = @base is null || TryResolve(@base, baseSide, path, consequence, out baseResult);
        var headResolved = head is null || TryResolve(head, headSide, path, consequence, out headResult);
        if (!baseResolved || !headResolved)
        {
            return;
        }

        if (baseResult is not null && headResult is null)
        {
            changes.Add(new DocumentChange(path, $"Method '{method}' no longer has a result: it can only be called as a notification.", ChangeSeverity.Breaking));
        }
        else if (baseResult is null && headResult is not null)
        {
            changes.Add(new DocumentChange(path, $"Method '{method}' now has a result.", ChangeSeverity.NonBreaking));
        }
        else if (baseResult is not null && headResult is not null)
        {
            CompareSchema(baseResult.Schema, baseSide, headResult.Schema, headSide, $"{path}/schema", $"Result schema of method '{method}' changed.", changes);
        }
    }

    private void CompareErrors(string method, IList<OpenRpcReferenceable<OpenRpcError>>? @base, Side baseSide, IList<OpenRpcReferenceable<OpenRpcError>>? head, Side headSide, List<DocumentChange> changes)
    {
        var baseCodes = ResolveErrors(method, @base, baseSide);
        var headCodes = ResolveErrors(method, head, headSide);
        if (baseCodes is null || headCodes is null)
        {
            return;
        }

        foreach (var code in baseCodes.Except(headCodes).Order())
        {
            changes.Add(new DocumentChange($"methods/{method}/errors/{code}", $"Error {code} of method '{method}' is no longer documented.", ChangeSeverity.NonBreaking));
        }

        foreach (var code in headCodes.Except(baseCodes).Order())
        {
            changes.Add(new DocumentChange($"methods/{method}/errors/{code}", $"Error {code} was added to method '{method}'.", ChangeSeverity.NonBreaking));
        }
    }

    /// <summary>The error codes of a method, or <see langword="null"/> when any error is a reference that does not resolve.</summary>
    private HashSet<int>? ResolveErrors(string method, IList<OpenRpcReferenceable<OpenRpcError>>? items, Side side)
    {
        var codes = new HashSet<int>();
        var complete = true;
        for (var i = 0; i < (items?.Count ?? 0); i++)
        {
            if (TryResolve(items![i], side, $"methods/{method}/errors/{i}", $"the errors of method '{method}' were not compared", out var error))
            {
                codes.Add(error!.Code);
            }
            else
            {
                complete = false;
            }
        }

        return complete ? codes : null;
    }

    private void CompareSchemas(Side @base, Side head, List<DocumentChange> changes)
    {
        var baseSchemas = @base.Document.Components?.Schemas ?? new Dictionary<string, JsonNode?>();
        var headSchemas = head.Document.Components?.Schemas ?? new Dictionary<string, JsonNode?>();

        foreach (var (name, schema) in baseSchemas)
        {
            if (!headSchemas.TryGetValue(name, out var headSchema))
            {
                changes.Add(new DocumentChange($"components/schemas/{name}", $"Schema '{name}' was removed.", ChangeSeverity.Breaking));
            }
            else
            {
                CompareSchema(schema, @base, headSchema, head, $"components/schemas/{name}", $"Schema '{name}' changed.", changes);
            }
        }

        foreach (var name in headSchemas.Keys.Where(name => !baseSchemas.ContainsKey(name)))
        {
            changes.Add(new DocumentChange($"components/schemas/{name}", $"Schema '{name}' was added.", ChangeSeverity.NonBreaking));
        }
    }

    private void CompareSchema(JsonNode? @base, Side baseSide, JsonNode? head, Side headSide, string path, string message, List<DocumentChange> changes)
    {
        var baseTargets = CollectSchemaTargets(@base, baseSide, path);
        var headTargets = CollectSchemaTargets(head, headSide, path);
        if (!SchemaEquals(@base, head)
            || baseTargets.Any(entry => headTargets.TryGetValue(entry.Key, out var target) && !SchemaEquals(entry.Value, target)))
        {
            changes.Add(new DocumentChange(path, message, ChangeSeverity.Breaking));
        }
    }

    /// <summary>
    /// Walks the reachable schema graph without expanding recursive references. Each target is compared at the
    /// first reference that reaches it. Visit object keys in ordinal order so equivalent documents agree on that path.
    /// </summary>
    private Dictionary<string, JsonNode> CollectSchemaTargets(JsonNode? schema, Side side, string path)
    {
        var targets = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
        var visited = new HashSet<JsonNode>(ReferenceEqualityComparer.Instance);
        var pending = new Queue<(JsonNode? Schema, JsonObject? Resource, string Path)>();
        pending.Enqueue((schema, null, path));

        while (pending.TryDequeue(out var item))
        {
            Visit(item.Schema, item.Resource, item.Path, inSchemaMap: false);
        }

        return targets;

        void Visit(JsonNode? node, JsonObject? resource, string location, bool inSchemaMap)
        {
            if (node is JsonObject obj)
            {
                // Match the validator's handling of a schema resource's fragment-only references.
                if (!inSchemaMap && StartsSchemaResource(obj))
                {
                    resource = obj;
                }

                foreach (var (key, value) in obj.OrderBy(property => property.Key, StringComparer.Ordinal))
                {
                    if (!inSchemaMap && (AnnotationKeywords.Contains(key) || LiteralKeywords.Contains(key)))
                    {
                        continue;
                    }

                    if (!inSchemaMap && key == "$ref" && value is JsonValue refValue && refValue.TryGetValue<string>(out var reference))
                    {
                        var target = reference.StartsWith('#') ? ResolvePointer(resource ?? side.Root, reference) : null;
                        if (target is not JsonObject && !(target is JsonValue flag && flag.TryGetValue<bool>(out _)))
                        {
                            Unresolved(side, location, reference, "the schema there was compared by its reference only");
                        }
                        else if (visited.Add(target))
                        {
                            var targetPath = $"{location}/$ref";
                            targets.Add(targetPath, target);
                            var targetResource = EnclosingSchemaResource(target);
                            pending.Enqueue((target, targetResource, targetPath));
                        }
                    }
                    else
                    {
                        var token = key.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);
                        Visit(value, resource, $"{location}/{token}", inSchemaMap: !inSchemaMap && SchemaMaps.Contains(key));
                    }
                }
            }
            else if (node is JsonArray array)
            {
                for (var i = 0; i < array.Count; i++)
                {
                    Visit(array[i], resource, $"{location}/{i}", inSchemaMap: false);
                }
            }
        }
    }

    private static JsonObject? EnclosingSchemaResource(JsonNode node)
    {
        for (var ancestor = node.Parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (ancestor is JsonObject obj && StartsSchemaResource(obj))
            {
                return obj;
            }
        }

        return null;
    }

    private static bool StartsSchemaResource(JsonObject node) =>
        node["$id"] is JsonValue value && value.TryGetValue<string>(out var id) && !id.StartsWith('#');

    /// <summary>
    /// The methods of a document by name. An entry given as a reference is resolved within the document, following
    /// references that point at other references; one that does not resolve to a Method Object (an external
    /// reference, say) is recorded as unresolved instead of being compared.
    /// </summary>
    private (Dictionary<string, OpenRpcMethod> Methods, bool Incomplete) Methods(Side side)
    {
        var methods = new Dictionary<string, OpenRpcMethod>(StringComparer.Ordinal);
        var incomplete = false;
        for (var i = 0; i < side.Document.Methods.Count; i++)
        {
            var entry = side.Document.Methods[i];
            if (entry.Value is { } inline)
            {
                methods[inline.Name] = inline;
            }
            else if (entry.Reference is { } reference)
            {
                if (ReadFragment(side, reference.Ref, target => target, method => method) is { } resolved)
                {
                    methods[resolved.Name] = resolved;
                }
                else
                {
                    Unresolved(side, $"methods/{i}", reference.Ref, "that method was not compared");
                    incomplete = true;
                }
            }
        }

        return (methods, incomplete);
    }

    private bool TryResolve(OpenRpcReferenceable<OpenRpcContentDescriptor> item, Side side, string path, string consequence, out OpenRpcContentDescriptor? value)
    {
        value = item.Value;
        if (value is not null || item.Reference is not { } reference)
        {
            return value is not null;
        }

        // A param slot of a method is where the reader reads a Content Descriptor wherever it was found.
        value = Lookup(reference, "contentDescriptors", side.Document.Components?.ContentDescriptors)
            ?? ReadFragment(side, reference.Ref, target => new JsonObject { ["name"] = "_", ["params"] = new JsonArray(target) }, method => method.Params.FirstOrDefault()?.Value);
        return value is not null || Unresolved(side, path, reference.Ref, consequence);
    }

    private bool TryResolve(OpenRpcReferenceable<OpenRpcError> item, Side side, string path, string consequence, out OpenRpcError? value)
    {
        value = item.Value;
        if (value is not null || item.Reference is not { } reference)
        {
            return value is not null;
        }

        value = Lookup(reference, "errors", side.Document.Components?.Errors)
            ?? ReadFragment(side, reference.Ref, target => new JsonObject { ["name"] = "_", ["params"] = new JsonArray(), ["errors"] = new JsonArray(target) }, method => method.Errors?.FirstOrDefault()?.Value);
        return value is not null || Unresolved(side, path, reference.Ref, consequence);
    }

    /// <summary>Records a reference that could not be followed. Returns <see langword="false"/>, for use in a resolve.</summary>
    private bool Unresolved(Side side, string path, string reference, string consequence)
    {
        _unresolved.Add(new UnresolvedReference(side.Name, path, reference));
        var why = reference.StartsWith('#') ? "does not resolve within the document" : "points outside the document, which diff does not follow";
        _warnings.Add($"The {side.Name} document's {path} reference '{reference}' {why}, so {consequence}.");
        return false;
    }

    /// <summary>
    /// Reads what an internal reference points at with the document reader, so every field is kept. The reader reads
    /// whole documents, so the target is placed in the smallest one, inside a method built by <paramref name="asMethod"/>.
    /// References inside the target, such as a param's, are resolved against the real document by the comparison.
    /// </summary>
    private static T? ReadFragment<T>(Side side, string reference, Func<JsonObject, JsonObject> asMethod, Func<OpenRpcMethod, T?> pick)
        where T : class
    {
        if (Follow(side.Root, reference) is not { } target)
        {
            return null;
        }

        var wrapper = new JsonObject
        {
            ["openrpc"] = side.Root?["openrpc"]?.DeepClone(),
            ["info"] = new JsonObject { ["title"] = "", ["version"] = "" },
            ["methods"] = new JsonArray(asMethod((JsonObject)target.DeepClone())),
        };
        var result = OpenRpcStringReader.Read(wrapper.ToJsonString());
        return !result.HasErrors && result.Document?.Methods.FirstOrDefault()?.Value is { } method ? pick(method) : null;
    }

    /// <summary>
    /// The object an internal reference points at, following references that point at other references. Returns
    /// <see langword="null"/> for a reference outside the document, one that points at nothing, or a cycle.
    /// </summary>
    private static JsonObject? Follow(JsonNode? root, string reference)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        JsonObject? target = null;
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

        return target;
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

    /// <summary>The component a <c>#/components/{section}/{name}</c> reference points at; references elsewhere are not followed.</summary>
    private static T? Lookup<T>(OpenRpcReference reference, string section, IDictionary<string, T>? components)
        where T : class
    {
        var prefix = $"#/components/{section}/";
        if (components is null || !reference.Ref.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var key = Uri.UnescapeDataString(reference.Ref[prefix.Length..]).Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
        return components.TryGetValue(key, out var component) ? component : null;
    }

    /// <summary>One of the two documents, with its JSON form for following references, parsed once when first needed.</summary>
    private sealed class Side(string name, OpenRpcDocument document)
    {
        private JsonNode? _root;

        /// <summary><c>base</c> or <c>head</c>.</summary>
        public string Name { get; } = name;

        public OpenRpcDocument Document { get; } = document;

        public JsonNode? Root => _root ??= JsonNode.Parse(OpenRpcJsonWriter.Write(Document));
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

                    // The order of property names in "required" does not affect validation.
                    if (!inSchemaMap && key == "required" && result[key] is JsonArray required
                        && required.All(item => item is JsonValue name && name.TryGetValue<string>(out _)))
                    {
                        result[key] = new JsonArray([.. required
                            .OrderBy(item => item!.GetValue<string>(), StringComparer.Ordinal)
                            .Select(item => item?.DeepClone())]);
                    }
                }

                return result;
            case JsonArray array:
                return new JsonArray([.. array.Select(item => Normalize(item, inSchemaMap: false))]);
            default:
                return node?.DeepClone();
        }
    }
}

/// <summary>A reference a comparison could not follow, so what it points at was not compared.</summary>
/// <param name="Document">Which document the reference is in: <c>base</c> or <c>head</c>.</param>
/// <param name="Path">Where the reference is, such as <c>methods/add/params/0</c>.</param>
/// <param name="Reference">The reference's <c>$ref</c> value.</param>
internal sealed record UnresolvedReference(string Document, string Path, string Reference);
