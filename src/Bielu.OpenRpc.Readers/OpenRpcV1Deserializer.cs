using System.Text.Json.Nodes;
using Bielu.OpenRpc.Models;

namespace Bielu.OpenRpc.Readers;

/// <summary>
/// Walks a <see cref="JsonNode"/> tree, parsed from JSON or converted from YAML, into an <see cref="OpenRpcDocument"/>,
/// collecting diagnostics rather than throwing. Missing required fields get defaults, so the result stays inspectable.
/// </summary>
internal sealed class OpenRpcV1Deserializer(ParsingContext context)
{
    private static readonly string[] DocumentFields = ["$schema", "openrpc", "info", "externalDocs", "servers", "methods", "components"];
    private static readonly string[] InfoFields = ["title", "description", "termsOfService", "version", "contact", "license"];
    private static readonly string[] ContactFields = ["name", "email", "url"];
    private static readonly string[] LicenseFields = ["name", "url"];
    private static readonly string[] ExternalDocsFields = ["description", "url"];
    private static readonly string[] ServerFields = ["url", "name", "summary", "description", "variables"];
    private static readonly string[] ServerVariableFields = ["default", "enum", "description"];
    private static readonly string[] MethodFields = ["name", "summary", "description", "tags", "paramStructure", "params", "result", "errors", "links", "examples", "deprecated", "servers", "externalDocs"];
    private static readonly string[] TagFields = ["name", "description", "externalDocs"];
    private static readonly string[] ContentDescriptorFields = ["name", "summary", "description", "schema", "required", "deprecated"];
    private static readonly string[] ErrorFields = ["code", "message", "data"];
    private static readonly string[] LinkFields = ["name", "summary", "description", "method", "params", "server"];
    private static readonly string[] ExamplePairingFields = ["name", "description", "params", "result"];
    private static readonly string[] ExampleFields = ["name", "summary", "description", "value"];
    private static readonly string[] ComponentsFields = ["schemas", "contentDescriptors", "errors", "links", "examples", "examplePairings", "tags"];
    private static readonly string[] ReferenceFields = ["$ref"];

    public OpenRpcDocument Deserialize(JsonNode? root)
    {
        if (root is not JsonObject obj)
        {
            context.Error("/", "The root of an OpenRPC document must be an object.");
            return new OpenRpcDocument { OpenRpc = string.Empty, Info = EmptyInfo(), Methods = [] };
        }

        var document = new OpenRpcDocument
        {
            Schema = OptionalString(obj, "$schema", string.Empty),
            OpenRpc = RequiredString(obj, "openrpc", string.Empty),
            Info = Info(obj["info"], "/info"),
            ExternalDocs = Optional(obj, "externalDocs", string.Empty, ExternalDocs),
            Servers = List(obj, "servers", string.Empty, required: false, Server),
            Methods = List(obj, "methods", string.Empty, required: true, (node, path) => Referenceable(node, path, Method)) ?? [],
            Components = Optional(obj, "components", string.Empty, Components),
            Extensions = Extensions(obj, DocumentFields, string.Empty),
        };

        if (document.OpenRpc.Length > 0 && !OpenRpcVersionExtensions.TryParse(document.OpenRpc, out _))
        {
            context.Warn("/openrpc", $"Unrecognized OpenRPC version '{document.OpenRpc}'; this library reads 1.0.x to 1.4.x.");
        }

        return document;
    }

    private OpenRpcInfo Info(JsonNode? node, string path)
    {
        if (Object(node, path, "info", required: true) is not { } obj)
        {
            return EmptyInfo();
        }

        return new OpenRpcInfo
        {
            Title = RequiredString(obj, "title", path),
            Description = OptionalString(obj, "description", path),
            TermsOfService = OptionalString(obj, "termsOfService", path),
            Version = RequiredString(obj, "version", path),
            Contact = Optional(obj, "contact", path, (contactNode, contactPath) => Object(contactNode, contactPath, "contact") is { } contact
                ? new OpenRpcContact
                {
                    Name = OptionalString(contact, "name", contactPath),
                    Email = OptionalString(contact, "email", contactPath),
                    Url = OptionalString(contact, "url", contactPath),
                    Extensions = Extensions(contact, ContactFields, contactPath),
                }
                : null),
            License = Optional(obj, "license", path, (licenseNode, licensePath) => Object(licenseNode, licensePath, "license") is { } license
                ? new OpenRpcLicense
                {
                    Name = RequiredString(license, "name", licensePath),
                    Url = OptionalString(license, "url", licensePath),
                    Extensions = Extensions(license, LicenseFields, licensePath),
                }
                : null),
            Extensions = Extensions(obj, InfoFields, path),
        };
    }

    private OpenRpcExternalDocs? ExternalDocs(JsonNode node, string path) =>
        Object(node, path, "externalDocs") is { } obj
            ? new OpenRpcExternalDocs
            {
                Description = OptionalString(obj, "description", path),
                Url = RequiredString(obj, "url", path),
                Extensions = Extensions(obj, ExternalDocsFields, path),
            }
            : null;

    private OpenRpcServer? Server(JsonNode node, string path) =>
        Object(node, path, "A server") is { } obj
            ? new OpenRpcServer
            {
                Url = RequiredString(obj, "url", path),
                Name = OptionalString(obj, "name", path),
                Summary = OptionalString(obj, "summary", path),
                Description = OptionalString(obj, "description", path),
                Variables = Map(obj, "variables", path, ServerVariable),
                Extensions = Extensions(obj, ServerFields, path),
            }
            : null;

    private OpenRpcServerVariable? ServerVariable(JsonNode node, string path)
    {
        if (Object(node, path, "A server variable") is not { } obj)
        {
            return null;
        }

        Unrecognized(obj, ServerVariableFields, path);
        return new OpenRpcServerVariable
        {
            Default = RequiredString(obj, "default", path),
            Enum = List(obj, "enum", path, required: false, (item, itemPath) => StringValue(item, itemPath, "An enum value")),
            Description = OptionalString(obj, "description", path),
        };
    }

    private OpenRpcMethod? Method(JsonObject obj, string path) => new()
    {
        Name = RequiredString(obj, "name", path),
        Summary = OptionalString(obj, "summary", path),
        Description = OptionalString(obj, "description", path),
        Tags = List(obj, "tags", path, required: false, (node, itemPath) => Referenceable(node, itemPath, Tag)),
        ParamStructure = ParamStructure(obj, path),
        Params = List(obj, "params", path, required: true, (node, itemPath) => Referenceable(node, itemPath, ContentDescriptor)) ?? [],
        Result = Optional(obj, "result", path, (node, itemPath) => Referenceable(node, itemPath, ContentDescriptor)),
        Errors = List(obj, "errors", path, required: false, (node, itemPath) => Referenceable(node, itemPath, Error)),
        Links = List(obj, "links", path, required: false, (node, itemPath) => Referenceable(node, itemPath, Link)),
        Examples = List(obj, "examples", path, required: false, (node, itemPath) => Referenceable(node, itemPath, ExamplePairing)),
        Deprecated = OptionalBool(obj, "deprecated", path),
        Servers = List(obj, "servers", path, required: false, Server),
        ExternalDocs = Optional(obj, "externalDocs", path, ExternalDocs),
        Extensions = Extensions(obj, MethodFields, path),
    };

    private OpenRpcParamStructure? ParamStructure(JsonObject obj, string path)
    {
        if (OptionalString(obj, "paramStructure", path) is not { } text)
        {
            return null;
        }

        if (OpenRpcParamStructureExtensions.TryParse(text, out var structure))
        {
            return structure;
        }

        context.Error($"{path}/paramStructure", $"paramStructure must be 'by-name', 'by-position' or 'either', not '{text}'.");
        return null;
    }

    private OpenRpcTag? Tag(JsonObject obj, string path) => new()
    {
        Name = RequiredString(obj, "name", path),
        Description = OptionalString(obj, "description", path),
        ExternalDocs = Optional(obj, "externalDocs", path, ExternalDocs),
        Extensions = Extensions(obj, TagFields, path),
    };

    private OpenRpcContentDescriptor? ContentDescriptor(JsonObject obj, string path)
    {
        var schema = obj["schema"];
        if (schema is null)
        {
            context.Error($"{path}/schema", "schema is required.");
        }

        return new OpenRpcContentDescriptor
        {
            Name = RequiredString(obj, "name", path),
            Summary = OptionalString(obj, "summary", path),
            Description = OptionalString(obj, "description", path),
            Schema = schema?.DeepClone() ?? new JsonObject(),
            Required = OptionalBool(obj, "required", path),
            Deprecated = OptionalBool(obj, "deprecated", path),
            Extensions = Extensions(obj, ContentDescriptorFields, path),
        };
    }

    private OpenRpcError? Error(JsonObject obj, string path)
    {
        Unrecognized(obj, ErrorFields, path);
        return new OpenRpcError
        {
            Code = RequiredInt(obj, "code", path),
            Message = RequiredString(obj, "message", path),
            Data = obj["data"]?.DeepClone(),
        };
    }

    private OpenRpcLink? Link(JsonObject obj, string path) => new()
    {
        Name = OptionalString(obj, "name", path),
        Summary = OptionalString(obj, "summary", path),
        Description = OptionalString(obj, "description", path),
        Method = OptionalString(obj, "method", path),
        Params = Object(obj["params"], $"{path}/params", "params", required: false) is { } parameters
            ? parameters.ToDictionary(pair => pair.Key, pair => pair.Value?.DeepClone())
            : null,
        Server = Optional(obj, "server", path, Server),
        Extensions = Extensions(obj, LinkFields, path),
    };

    private OpenRpcExamplePairing? ExamplePairing(JsonObject obj, string path)
    {
        Unrecognized(obj, ExamplePairingFields, path);
        return new OpenRpcExamplePairing
        {
            Name = RequiredString(obj, "name", path),
            Description = OptionalString(obj, "description", path),
            Params = List(obj, "params", path, required: true, (node, itemPath) => Referenceable(node, itemPath, Example)) ?? [],
            Result = Optional(obj, "result", path, (node, itemPath) => Referenceable(node, itemPath, Example)),
        };
    }

    private OpenRpcExample? Example(JsonObject obj, string path)
    {
        if (!obj.ContainsKey("value"))
        {
            context.Error($"{path}/value", "value is required.");
        }

        return new OpenRpcExample
        {
            Name = RequiredString(obj, "name", path),
            Summary = OptionalString(obj, "summary", path),
            Description = OptionalString(obj, "description", path),
            Value = obj["value"]?.DeepClone(),
            Extensions = Extensions(obj, ExampleFields, path),
        };
    }

    private OpenRpcComponents? Components(JsonNode node, string path)
    {
        if (Object(node, path, "components") is not { } obj)
        {
            return null;
        }

        Unrecognized(obj, ComponentsFields, path);
        return new OpenRpcComponents
        {
            Schemas = Object(obj["schemas"], $"{path}/schemas", "schemas", required: false) is { } schemas
                ? schemas.ToDictionary(pair => pair.Key, pair => pair.Value?.DeepClone())
                : null,
            ContentDescriptors = Map(obj, "contentDescriptors", path, (item, itemPath) => Inline(item, itemPath, ContentDescriptor)),
            Errors = Map(obj, "errors", path, (item, itemPath) => Inline(item, itemPath, Error)),
            Links = Map(obj, "links", path, (item, itemPath) => Inline(item, itemPath, Link)),
            Examples = Map(obj, "examples", path, (item, itemPath) => Inline(item, itemPath, Example)),
            ExamplePairings = Map(obj, "examplePairings", path, (item, itemPath) => Inline(item, itemPath, ExamplePairing)),
            Tags = Map(obj, "tags", path, (item, itemPath) => Inline(item, itemPath, Tag)),
        };
    }

    /// <summary>Reads a value that may be either the object itself or a Reference Object.</summary>
    private OpenRpcReferenceable<T>? Referenceable<T>(JsonNode node, string path, Func<JsonObject, string, T?> read)
        where T : class, IOpenRpcSerializable
    {
        if (Object(node, path, "The value") is not { } obj)
        {
            return null;
        }

        if (!obj.ContainsKey("$ref"))
        {
            return read(obj, path) is { } value ? OpenRpcReferenceable<T>.Of(value) : null;
        }

        Unrecognized(obj, ReferenceFields, path);
        if (RequiredString(obj, "$ref", path) is { Length: > 0 } reference)
        {
            return OpenRpcReferenceable<T>.Of(new OpenRpcReference { Ref = reference });
        }

        // A missing or non-string $ref has been reported already; an empty string has not.
        if (obj["$ref"] is JsonValue refValue && refValue.TryGetValue<string>(out _))
        {
            context.Error($"{path}/$ref", "$ref must not be empty.");
        }

        return null;
    }

    private T? Inline<T>(JsonNode node, string path, Func<JsonObject, string, T?> read)
        where T : class =>
        Object(node, path, "A component") is { } obj ? read(obj, path) : null;

    private T? Optional<T>(JsonObject obj, string name, string path, Func<JsonNode, string, T?> read)
        where T : class =>
        obj[name] is { } node ? read(node, $"{path}/{name}") : null;

    private List<T>? List<T>(JsonObject obj, string name, string path, bool required, Func<JsonNode, string, T?> read)
        where T : class
    {
        var listPath = $"{path}/{name}";
        switch (obj[name])
        {
            case null when required:
                context.Error(listPath, $"{name} is required.");
                return null;
            case null:
                return null;
            case JsonArray array:
                var items = new List<T>(array.Count);
                for (var i = 0; i < array.Count; i++)
                {
                    var itemPath = $"{listPath}/{i}";
                    if (array[i] is null)
                    {
                        context.Error(itemPath, $"An item of {name} must not be null.");
                    }
                    else if (read(array[i]!, itemPath) is { } item)
                    {
                        items.Add(item);
                    }
                }

                return items;
            default:
                context.Error(listPath, $"{name} must be an array.");
                return null;
        }
    }

    private Dictionary<string, T>? Map<T>(JsonObject obj, string name, string path, Func<JsonNode, string, T?> read)
        where T : class
    {
        var mapPath = $"{path}/{name}";
        if (Object(obj[name], mapPath, name, required: false) is not { } map)
        {
            return null;
        }

        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var (key, node) in map)
        {
            var itemPath = $"{mapPath}/{Escape(key)}";
            if (node is null)
            {
                context.Error(itemPath, $"An entry of {name} must not be null.");
            }
            else if (read(node, itemPath) is { } value)
            {
                result[key] = value;
            }
        }

        return result;
    }

    /// <summary>Returns <paramref name="node"/> as an object, reporting an error when it is something else (or, if <paramref name="required"/>, missing).</summary>
    private JsonObject? Object(JsonNode? node, string path, string what, bool required = false)
    {
        switch (node)
        {
            case JsonObject obj:
                return obj;
            case null:
                if (required)
                {
                    context.Error(path, $"{what} is required.");
                }

                return null;
            default:
                context.Error(path, $"{what} must be an object.");
                return null;
        }
    }

    private string RequiredString(JsonObject obj, string name, string path)
    {
        if (obj[name] is null)
        {
            context.Error($"{path}/{name}", $"{name} is required.");
            return string.Empty;
        }

        return OptionalString(obj, name, path) ?? string.Empty;
    }

    private string? OptionalString(JsonObject obj, string name, string path) =>
        obj[name] is { } node ? StringValue(node, $"{path}/{Escape(name)}", name) : null;

    private string? StringValue(JsonNode node, string path, string what)
    {
        if (node is JsonValue value && value.TryGetValue<string>(out var text))
        {
            return text;
        }

        context.Error(path, $"{what} must be a string.");
        return null;
    }

    private bool? OptionalBool(JsonObject obj, string name, string path)
    {
        if (obj[name] is not { } node)
        {
            return null;
        }

        if (node is JsonValue value && value.TryGetValue<bool>(out var result))
        {
            return result;
        }

        context.Error($"{path}/{name}", $"{name} must be a boolean.");
        return null;
    }

    private int RequiredInt(JsonObject obj, string name, string path)
    {
        switch (obj[name])
        {
            case null:
                context.Error($"{path}/{name}", $"{name} is required.");
                return 0;
            case JsonValue value when value.TryGetValue<int>(out var result):
                return result;
            default:
                context.Error($"{path}/{name}", $"{name} must be an integer.");
                return 0;
        }
    }

    /// <summary>Keeps every field that is not a fixed field as an extension, warning about non-<c>x-</c> ones when asked to.</summary>
    private Dictionary<string, JsonNode?>? Extensions(JsonObject obj, string[] knownFields, string path)
    {
        Dictionary<string, JsonNode?>? extensions = null;
        foreach (var (key, value) in obj)
        {
            if (knownFields.Contains(key, StringComparer.Ordinal))
            {
                continue;
            }

            if (!key.StartsWith("x-", StringComparison.Ordinal) && !context.Settings.IgnoreUnrecognizedFields)
            {
                context.Warn($"{path}/{Escape(key)}", $"'{key}' is not a known field; extension field names must start with 'x-'.");
            }

            extensions ??= new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
            extensions[key] = value?.DeepClone();
        }

        return extensions;
    }

    /// <summary>Warns about, and drops, the unknown fields of an object that cannot carry extensions.</summary>
    private void Unrecognized(JsonObject obj, string[] knownFields, string path)
    {
        foreach (var (key, _) in obj)
        {
            if (!knownFields.Contains(key, StringComparer.Ordinal))
            {
                context.Warn($"{path}/{Escape(key)}", $"'{key}' is not a field of this object, which cannot carry extensions; it is ignored.");
            }
        }
    }

    private static string Escape(string token) =>
        token.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    private static OpenRpcInfo EmptyInfo() => new() { Title = string.Empty, Version = string.Empty };
}
