using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Bielu.OpenRpc.Models;

namespace Bielu.OpenRpc.Validation;

/// <summary>
/// Checks the rules of the OpenRPC Specification that the type system does not enforce: unique method, param
/// and error names or codes, required params before optional ones, internal references that resolve to the
/// right kind of component, and Specification Extension names.
/// </summary>
/// <remarks>
/// References outside the document (any <c>$ref</c> not starting with <c>#</c>) are not followed. Advisory findings,
/// such as a method name using the reserved <c>rpc.</c> prefix, are reported as warnings.
/// </remarks>
public static partial class OpenRpcValidator
{
    private const string ContentDescriptorsSection = "contentDescriptors";
    private const string ErrorsSection = "errors";
    private const string ExamplePairingsSection = "examplePairings";
    private const string ExamplesSection = "examples";
    private const string LinksSection = "links";
    private const string TagsSection = "tags";

    /// <summary>The service discovery method the specification defines.</summary>
    private const string DiscoverMethodName = "rpc.discover";

    /// <summary>Validates <paramref name="document"/>.</summary>
    /// <param name="document">The document to validate.</param>
    /// <returns>The errors and warnings found, in document order.</returns>
    public static IReadOnlyList<OpenRpcDiagnostic> Validate(OpenRpcDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var walker = new Walker(document);
        walker.Run();
        return walker.Diagnostics;
    }

    [GeneratedRegex(@"\{([^{}]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex ServerVariablePattern();

    private sealed class Walker(OpenRpcDocument document)
    {
        /// <summary>The serialized document internal references resolve against; <see langword="null"/> if it cannot be serialized.</summary>
        private readonly JsonNode? _root = TrySerialize(document);
        private readonly HashSet<string> _methodNames = new(StringComparer.Ordinal);
        private readonly HashSet<string> _validatedMethodTargets = new(StringComparer.Ordinal);

        public List<OpenRpcDiagnostic> Diagnostics { get; } = [];

        public void Run()
        {
            ValidateVersion();
            ValidateExtensions(document, string.Empty);
            ValidateInfo(document.Info, "/info");
            ValidateExternalDocs(document.ExternalDocs, "/externalDocs");
            ValidateServers(document.Servers, "/servers");

            foreach (var method in document.Methods)
            {
                if (method.Value is { Name: { } name })
                {
                    _methodNames.Add(name);
                }
            }

            var seenNames = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < document.Methods.Count; i++)
            {
                var path = $"/methods/{i}";
                var method = document.Methods[i];
                if (method.Reference is { } reference)
                {
                    // A referenced method counts towards name uniqueness like an inline one; the method itself is
                    // validated where it is defined.
                    if (ResolveMethodReference(reference, path) is { Length: > 0 } referencedName && !seenNames.Add(referencedName))
                    {
                        Error(path, $"The referenced method name '{referencedName}' is used by another method; names must be unique.");
                    }

                    continue;
                }

                if (method.Value is null)
                {
                    Error(path, "A method must be either a Method Object or a Reference Object.");
                    continue;
                }

                if (!string.IsNullOrEmpty(method.Value.Name) && !seenNames.Add(method.Value.Name))
                {
                    Error($"{path}/name", $"The method name '{method.Value.Name}' is used by another method; names must be unique. Give overloads distinct RPC names or describe the shared RPC name once.");
                }

                ValidateMethod(method.Value, path);
            }

            ValidateComponents(document.Components, "/components");
        }

        private void ValidateVersion()
        {
            if (OpenRpcVersionExtensions.TryParse(document.OpenRpc, out _))
            {
                return;
            }

            if (OpenRpcVersionExtensions.IsWellFormed(document.OpenRpc))
            {
                Warning("/openrpc", $"Unrecognized OpenRPC version '{document.OpenRpc}'; this library implements 1.0.x to {OpenRpcVersionExtensions.Latest.ToVersionString()[..3]}.x.");
            }
            else
            {
                Error("/openrpc", $"'{document.OpenRpc}' is not a valid OpenRPC version; expected a 'major.minor.patch' string such as {OpenRpcVersionExtensions.Latest.ToVersionString()}.");
            }
        }

        private void ValidateInfo(OpenRpcInfo info, string path)
        {
            RequireText(info.Title, $"{path}/title", "The info title");
            RequireText(info.Version, $"{path}/version", "The info version");
            ValidateExtensions(info, path);
            if (info.Contact is not null)
            {
                ValidateExtensions(info.Contact, $"{path}/contact");
            }

            if (info.License is not null)
            {
                ValidateExtensions(info.License, $"{path}/license");
            }
        }

        private void ValidateExternalDocs(OpenRpcExternalDocs? docs, string path)
        {
            if (docs is null)
            {
                return;
            }

            RequireText(docs.Url, $"{path}/url", "The external documentation URL");
            ValidateExtensions(docs, path);
        }

        private void ValidateServers(IList<OpenRpcServer>? servers, string path)
        {
            for (var i = 0; servers is not null && i < servers.Count; i++)
            {
                ValidateServer(servers[i], $"{path}/{i}");
            }
        }

        private void ValidateServer(OpenRpcServer server, string path)
        {
            RequireText(server.Url, $"{path}/url", "The server URL");
            ValidateExtensions(server, path);

            foreach (Match match in ServerVariablePattern().Matches(server.Url ?? string.Empty))
            {
                var name = match.Groups[1].Value;
                if (server.Variables is null || !server.Variables.ContainsKey(name))
                {
                    Warning($"{path}/url", $"The server URL uses the variable '{name}', which is not defined in its variables.");
                }
            }

            foreach (var (name, variable) in server.Variables ?? new Dictionary<string, OpenRpcServerVariable>())
            {
                if (variable.Enum is { Count: > 0 } values && !values.Contains(variable.Default))
                {
                    Warning($"{path}/variables/{Escape(name)}/default", $"The default '{variable.Default}' is not one of the variable's enum values.");
                }
            }
        }

        private void ValidateMethod(OpenRpcMethod method, string path)
        {
            RequireText(method.Name, $"{path}/name", "The method name");
            ValidateExtensions(method, path);

            if (method.ParamStructure is { } structure && !Enum.IsDefined(structure))
            {
                Error($"{path}/paramStructure", $"'{structure}' is not a param structure; expected 'by-name', 'by-position' or 'either'.");
            }

            if (method.Name is { } name
                && name.StartsWith("rpc.", StringComparison.Ordinal)
                && !string.Equals(name, DiscoverMethodName, StringComparison.Ordinal))
            {
                Warning($"{path}/name", $"The 'rpc.' prefix of '{name}' is reserved for JSON-RPC system extensions.");
            }

            for (var i = 0; method.Tags is not null && i < method.Tags.Count; i++)
            {
                ValidateReferenceable(method.Tags[i], $"{path}/tags/{i}", TagsSection, document.Components?.Tags, ValidateTag);
            }

            ValidateParams(method.Params, $"{path}/params");

            if (method.Result is not null)
            {
                ValidateReferenceable(method.Result, $"{path}/result", ContentDescriptorsSection, document.Components?.ContentDescriptors, ValidateContentDescriptor);
            }

            ValidateErrors(method.Errors, $"{path}/errors");

            for (var i = 0; method.Links is not null && i < method.Links.Count; i++)
            {
                ValidateReferenceable(method.Links[i], $"{path}/links/{i}", LinksSection, document.Components?.Links, ValidateLink);
            }

            for (var i = 0; method.Examples is not null && i < method.Examples.Count; i++)
            {
                var itemPath = $"{path}/examples/{i}";
                var pairing = ValidateReferenceable(method.Examples[i], itemPath, ExamplePairingsSection, document.Components?.ExamplePairings, ValidateExamplePairing);
                if (pairing?.Result is not null && method.Result is null)
                {
                    Warning($"{itemPath}/result", "The example has a result, but the method has none and can only be called as a notification.");
                }
            }

            ValidateServers(method.Servers, $"{path}/servers");
            ValidateExternalDocs(method.ExternalDocs, $"{path}/externalDocs");
        }

        private void ValidateParams(IList<OpenRpcReferenceable<OpenRpcContentDescriptor>> parameters, string path)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            string? firstOptional = null;
            for (var i = 0; i < parameters.Count; i++)
            {
                var itemPath = $"{path}/{i}";
                var parameter = ValidateReferenceable(parameters[i], itemPath, ContentDescriptorsSection, document.Components?.ContentDescriptors, ValidateContentDescriptor);
                if (parameter is null)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(parameter.Name) && !names.Add(parameter.Name))
                {
                    Error(itemPath, $"The param name '{parameter.Name}' is used by another param of the method; names must be unique.");
                }

                if (parameter.Required == true)
                {
                    if (firstOptional is not null)
                    {
                        Error(itemPath, $"The required param '{parameter.Name}' comes after the optional param '{firstOptional}'; optional params must come after every required one.");
                    }
                }
                else
                {
                    firstOptional ??= parameter.Name;
                }
            }
        }

        private void ValidateErrors(IList<OpenRpcReferenceable<OpenRpcError>>? errors, string path)
        {
            var codes = new HashSet<int>();
            for (var i = 0; errors is not null && i < errors.Count; i++)
            {
                var itemPath = $"{path}/{i}";
                var error = ValidateReferenceable(errors[i], itemPath, ErrorsSection, document.Components?.Errors, ValidateError);
                if (error is not null && !codes.Add(error.Code))
                {
                    Error($"{itemPath}/code", $"The error code {error.Code} is used by another error of the method; codes must be unique.");
                }
            }
        }

        private void ValidateError(OpenRpcError error, string path)
        {
            RequireText(error.Message, $"{path}/message", "The error message");

            // -32768 to -32000 is reserved. Of that range, JSON-RPC 2.0 predefines five codes and leaves -32099 to
            // -32000 to implementation-defined server errors, so only the rest is a likely mistake.
            var reserved = error.Code is >= -32768 and <= -32000;
            var predefined = error.Code is -32700 or -32600 or -32601 or -32602 or -32603 or (>= -32099 and <= -32000);
            if (reserved && !predefined)
            {
                Warning($"{path}/code", $"The error code {error.Code} is in the range -32768 to -32000, which JSON-RPC reserves for predefined errors.");
            }
        }

        private void ValidateContentDescriptor(OpenRpcContentDescriptor descriptor, string path)
        {
            RequireText(descriptor.Name, $"{path}/name", "The content descriptor name");
            ValidateExtensions(descriptor, path);
            ValidateSchema(descriptor.Schema, $"{path}/schema");
        }

        private void ValidateSchema(JsonNode? schema, string path)
        {
            switch (schema)
            {
                case JsonObject:
                    CheckSchemaReferences(schema, path);
                    break;
                case JsonValue value when value.GetValueKind() is JsonValueKind.True or JsonValueKind.False:
                    break;
                default:
                    Error(path, "A schema must be a JSON Schema object or a boolean.");
                    break;
            }
        }

        /// <summary>
        /// Checks the <c>$ref</c>s in a schema. <paramref name="isSchemaMap"/> marks an object whose keys are names
        /// (the value of <c>properties</c>, <c>$defs</c>, ...) and whose values are all schemas, so a property named
        /// <c>default</c> or <c>$ref</c> is not mistaken for a keyword. <paramref name="resource"/> is the nearest
        /// enclosing schema that sets a URI <c>$id</c>: fragment-only references inside it resolve against that schema
        /// rather than the document.
        /// </summary>
        private void CheckSchemaReferences(JsonNode? node, string path, bool isSchemaMap = false, JsonObject? resource = null)
        {
            switch (node)
            {
                case JsonObject obj:
                    if (!isSchemaMap && obj["$id"] is JsonValue idValue && idValue.TryGetValue<string>(out var id) && !id.StartsWith('#'))
                    {
                        // A plain-name "$id" such as "#pet" is an anchor; any other one starts a new schema resource.
                        resource = obj;
                    }

                    foreach (var (key, value) in obj)
                    {
                        var childPath = $"{path}/{Escape(key)}";
                        if (isSchemaMap)
                        {
                            CheckSchemaReferences(value, childPath, resource: resource);
                        }
                        else if (key == "$ref" && value is JsonValue refValue && refValue.TryGetValue<string>(out var reference))
                        {
                            CheckSchemaReference(reference, childPath, resource);
                        }
                        else if (key is not ("const" or "default" or "enum" or "examples"))
                        {
                            // Literal values may hold a '$ref' key that is data, not a reference, so they are skipped.
                            CheckSchemaReferences(value, childPath, isSchemaMap: key is "properties" or "patternProperties" or "definitions" or "$defs" or "dependentSchemas" or "dependencies", resource);
                        }
                    }

                    break;
                case JsonArray array:
                    for (var i = 0; i < array.Count; i++)
                    {
                        CheckSchemaReferences(array[i], $"{path}/{i}", resource: resource);
                    }

                    break;
            }
        }

        private void CheckSchemaReference(string reference, string path, JsonObject? resource)
        {
            if (resource is null || !reference.StartsWith('#'))
            {
                CheckReference(new OpenRpcReference { Ref = reference }, path, section: null);
                return;
            }

            if (!TryParsePointer(reference, out var tokens) || Resolve(resource, tokens) is null)
            {
                Error(path, $"The reference '{reference}' does not resolve to anything in the schema whose '$id' is '{resource["$id"]}'.");
            }
        }

        private void ValidateLink(OpenRpcLink link, string path)
        {
            ValidateExtensions(link, path);
            if (link.Method is { } method && !_methodNames.Contains(method))
            {
                Error($"{path}/method", $"The link calls the method '{method}', which is not defined in the document.");
            }

            if (link.Server is not null)
            {
                ValidateServer(link.Server, $"{path}/server");
            }
        }

        private void ValidateExamplePairing(OpenRpcExamplePairing pairing, string path)
        {
            RequireText(pairing.Name, $"{path}/name", "The example pairing name");
            for (var i = 0; i < pairing.Params.Count; i++)
            {
                ValidateReferenceable(pairing.Params[i], $"{path}/params/{i}", ExamplesSection, document.Components?.Examples, ValidateExample);
            }

            if (pairing.Result is not null)
            {
                ValidateReferenceable(pairing.Result, $"{path}/result", ExamplesSection, document.Components?.Examples, ValidateExample);
            }
        }

        private void ValidateExample(OpenRpcExample example, string path)
        {
            RequireText(example.Name, $"{path}/name", "The example name");
            ValidateExtensions(example, path);
        }

        private void ValidateTag(OpenRpcTag tag, string path)
        {
            RequireText(tag.Name, $"{path}/name", "The tag name");
            ValidateExtensions(tag, path);
            ValidateExternalDocs(tag.ExternalDocs, $"{path}/externalDocs");
        }

        private void ValidateComponents(OpenRpcComponents? components, string path)
        {
            if (components is null)
            {
                return;
            }

            foreach (var (name, schema) in components.Schemas ?? new Dictionary<string, JsonNode?>())
            {
                ValidateSchema(schema, $"{path}/schemas/{Escape(name)}");
            }

            ValidateSection(components.ContentDescriptors, $"{path}/{ContentDescriptorsSection}", ValidateContentDescriptor);
            ValidateSection(components.Errors, $"{path}/{ErrorsSection}", ValidateError);
            ValidateSection(components.Links, $"{path}/{LinksSection}", ValidateLink);
            ValidateSection(components.Examples, $"{path}/{ExamplesSection}", ValidateExample);
            ValidateSection(components.ExamplePairings, $"{path}/{ExamplePairingsSection}", ValidateExamplePairing);
            ValidateSection(components.Tags, $"{path}/{TagsSection}", ValidateTag);
        }

        private static void ValidateSection<T>(IDictionary<string, T>? section, string path, Action<T, string> validate)
        {
            foreach (var (name, value) in section ?? new Dictionary<string, T>())
            {
                validate(value, $"{path}/{Escape(name)}");
            }
        }

        /// <summary>
        /// Validates an inline value, or checks a reference and returns the component it points at, so callers can
        /// apply their own rules (unique names, codes) to referenced and inline values alike.
        /// </summary>
        private T? ValidateReferenceable<T>(
            OpenRpcReferenceable<T> item,
            string path,
            string section,
            IDictionary<string, T>? components,
            Action<T, string> validate)
            where T : class, IOpenRpcSerializable
        {
            if (item.Reference is { } reference)
            {
                return CheckReference(reference, path, section) is { } key && components is not null && components.TryGetValue(key, out var target)
                    ? target
                    : null;
            }

            if (item.Value is null)
            {
                Error(path, $"The value must be either an object or a Reference Object.");
                return null;
            }

            validate(item.Value, path);
            return item.Value;
        }

        /// <summary>
        /// Checks that an internal reference resolves and, when <paramref name="section"/> is given, that it points at
        /// an entry of that components section. Returns the entry's key when it does.
        /// </summary>
        private string? CheckReference(OpenRpcReference reference, string path, string? section) =>
            CheckReference(reference, path, section, out _);

        /// <inheritdoc cref="CheckReference(OpenRpcReference, string, string?)"/>
        /// <param name="target">The node the reference resolves to; <see langword="null"/> if it is external or does not resolve.</param>
        private string? CheckReference(OpenRpcReference reference, string path, string? section, out JsonNode? target)
        {
            target = null;
            if (string.IsNullOrEmpty(reference.Ref))
            {
                Error(path, "A Reference Object must have a non-empty '$ref'.");
                return null;
            }

            if (!reference.Ref.StartsWith('#'))
            {
                return null;
            }

            // A document that cannot be serialized (a referenceable with neither value nor reference, reported where
            // it occurs) gives nothing to resolve against, so only the reference's shape is checked.
            if (!TryParsePointer(reference.Ref, out var tokens) || (_root is not null && (target = Resolve(_root, tokens)) is null))
            {
                Error(path, $"The reference '{reference.Ref}' does not resolve to anything in the document.");
                return null;
            }

            if (section is null)
            {
                return null;
            }

            if (tokens is not ["components", var actualSection, var key] || actualSection != section)
            {
                Error(path, $"The reference '{reference.Ref}' must point at an entry of '#/components/{section}'.");
                return null;
            }

            return key;
        }

        private static JsonNode? TrySerialize(OpenRpcDocument document)
        {
            try
            {
                return document.ToJsonNode();
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException)
            {
                // ArgumentOutOfRangeException: an undefined enum value, such as a paramStructure, reported where it occurs.
                return null;
            }
        }

        /// <summary>
        /// Checks that an entry of <c>methods</c> given as a reference resolves to a Method Object, following
        /// internal references that point at other references, and returns that method's name.
        /// </summary>
        private string? ResolveMethodReference(OpenRpcReference reference, string path)
        {
            CheckReference(reference, path, section: null, out var target);
            var targetRef = reference.Ref;
            var visited = new HashSet<string>(StringComparer.Ordinal) { reference.Ref };
            while (target is JsonObject obj && obj["$ref"] is JsonValue next && next.TryGetValue<string>(out var nextRef))
            {
                if (!nextRef.StartsWith('#'))
                {
                    return null;
                }

                targetRef = nextRef;
                target = _root is not null && visited.Add(nextRef) && TryParsePointer(nextRef, out var tokens) ? Resolve(_root, tokens) : null;
                if (target is null)
                {
                    Error(path, $"The reference '{reference.Ref}' does not resolve to a Method Object.");
                    return null;
                }
            }

            // Nothing to check: the reference is external, does not resolve (already reported), or the document could not be serialized.
            if (target is null)
            {
                return null;
            }

            if (target is not JsonObject method
                || method["name"] is not JsonValue nameValue
                || !nameValue.TryGetValue<string>(out var name)
                || method["params"] is not JsonArray)
            {
                Error(path, $"The reference '{reference.Ref}' must point at a Method Object.");
                return null;
            }

            // An entry of 'methods' is validated there. A method anywhere else, such as in an extension (including
            // one nested inside a methods entry), is typed by nothing, so it is read and checked here, once however
            // many entries reference it.
            var targetPath = Uri.UnescapeDataString(targetRef[1..]);
            if (!IsMethodsEntry(targetPath) && _validatedMethodTargets.Add(targetPath))
            {
                ValidateMethod(ReadMethod(method), targetPath);
            }

            return name;
        }

        /// <summary>Whether <paramref name="pointer"/> is exactly an entry of the document's <c>methods</c> array, such as <c>/methods/0</c>.</summary>
        private static bool IsMethodsEntry(string pointer) =>
            pointer.StartsWith("/methods/", StringComparison.Ordinal)
            && pointer["/methods/".Length..] is { Length: > 0 } index
            && index.All(char.IsAsciiDigit);

        /// <summary>
        /// Reads the fields of a Method Object given as JSON that the method rules apply to: its name, params and
        /// result. A param or result that is not an object is kept as an empty value, which validation reports.
        /// </summary>
        private static OpenRpcMethod ReadMethod(JsonObject json) => new()
        {
            Name = ReadString(json, "name"),
            Params = json["params"] is JsonArray parameters ? parameters.Select(ReadContentDescriptor).ToList() : [],
            Result = json.ContainsKey("result") ? ReadContentDescriptor(json["result"]) : null,
        };

        private static OpenRpcReferenceable<OpenRpcContentDescriptor> ReadContentDescriptor(JsonNode? node) => node switch
        {
            JsonObject obj when obj.ContainsKey("$ref") => OpenRpcReferenceable<OpenRpcContentDescriptor>.Of(new OpenRpcReference { Ref = ReadString(obj, "$ref") }),
            JsonObject obj => new OpenRpcContentDescriptor
            {
                Name = ReadString(obj, "name"),
                Required = obj["required"] is JsonValue required && required.TryGetValue<bool>(out var isRequired) ? isRequired : null,

                // A missing schema stands in as an empty array, which ValidateSchema reports as neither an object nor a boolean.
                Schema = obj["schema"] ?? new JsonArray(),
            },
            _ => new OpenRpcReferenceable<OpenRpcContentDescriptor>(),
        };

        private static string ReadString(JsonObject obj, string key) =>
            obj[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : string.Empty;

        private static JsonNode? Resolve(JsonNode root, IReadOnlyList<string> tokens)
        {
            JsonNode? node = root;
            foreach (var token in tokens)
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

        private static bool TryParsePointer(string reference, out string[] tokens)
        {
            tokens = [];
            var pointer = Uri.UnescapeDataString(reference[1..]);
            if (pointer.Length == 0)
            {
                return true;
            }

            if (pointer[0] != '/')
            {
                return false;
            }

            tokens = pointer[1..]
                .Split('/')
                .Select(token => token.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal))
                .ToArray();
            return true;
        }

        private void ValidateExtensions(IOpenRpcExtensible extensible, string path)
        {
            foreach (var key in extensible.Extensions?.Keys ?? [])
            {
                if (!key.StartsWith("x-", StringComparison.Ordinal))
                {
                    Error($"{path}/{Escape(key)}", $"'{key}' is not a field of this object, and Specification Extensions must start with 'x-'.");
                }
            }
        }

        private void RequireText(string? value, string path, string what)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                Error(path, $"{what} is required and must not be empty.");
            }
        }

        private static string Escape(string token) =>
            token.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

        private void Error(string path, string message) => Diagnostics.Add(new OpenRpcDiagnostic(Path(path), message));

        private void Warning(string path, string message) => Diagnostics.Add(new OpenRpcDiagnostic(Path(path), message, isWarning: true));

        private static string Path(string path) => path.Length == 0 ? "/" : path;
    }
}
