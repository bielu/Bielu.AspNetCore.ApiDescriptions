using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;

namespace Bielu.AspNetCore.OpenRpc.Schemas;

/// <summary>
/// Creates the JSON Schemas of CLR types for one OpenRPC document. Object types go into the document's
/// <c>components/schemas</c> and are referenced from where they are used, so each is described once and recursive
/// types need no special handling.
/// </summary>
/// <remarks>
/// Schemas follow the <see cref="JsonSerializerOptions"/> the document was configured with (see
/// <see cref="OpenRpcOptions.SerializerOptions"/>), so they match what the JSON-RPC server actually sends.
/// </remarks>
public sealed class OpenRpcSchemaRegistry
{
    private const string SchemasPointer = "#/components/schemas/";

    private readonly JsonSerializerOptions _serializerOptions;
    private readonly Dictionary<Type, string> _names = [];
    private readonly HashSet<string> _usedNames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, JsonNode?> _components = new(StringComparer.Ordinal);
    private readonly HashSet<Type> _referencedTypes = [];
    private readonly Dictionary<Type, JsonObject> _inlineSchemas = [];

    internal OpenRpcSchemaRegistry(JsonSerializerOptions serializerOptions)
    {
        _serializerOptions = serializerOptions;
    }

    /// <summary>The options schemas are generated with, which also give the JSON contract of a type.</summary>
    internal JsonSerializerOptions SerializerOptions => _serializerOptions;

    /// <summary>The schemas registered so far, keyed by component name.</summary>
    internal IDictionary<string, JsonNode?> Components => _components;

    /// <summary>Returns the schema of <paramref name="type"/>: a <c>$ref</c> to a component for an object type, or the schema itself otherwise.</summary>
    /// <param name="type">The type to describe.</param>
    /// <returns>A new schema node the caller owns.</returns>
    public JsonNode GetSchema(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        var exporterOptions = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = HoistObjectSchema,
        };
        return JsonSchemaExporter.GetJsonSchemaAsNode(_serializerOptions, type, exporterOptions);
    }

    /// <summary>
    /// Moves an object type's schema into the components and returns a reference to it. The exporter builds schemas
    /// bottom-up, so the properties of an object have already been replaced by references when it gets here.
    /// </summary>
    private JsonNode HoistObjectSchema(JsonSchemaExporterContext context, JsonNode schema)
    {
        if (schema is not JsonObject obj)
        {
            return schema;
        }

        // When a type occurs again within one schema, the exporter writes a '$ref' to the path of its first occurrence:
        // to an enclosing schema for a type that contains itself, or to one already finished. Moving schemas into the
        // components breaks those paths, so such a stub is replaced by a reference to the type's component. Objects
        // always get a component, stored when their schema is complete. A collection is inlined until a stub refers to
        // it (Pet.Children being a List<Pet> inside a Pet); then its inline schema, or the one still to come, is stored.
        var type = context.TypeInfo.Type;
        var name = NameOf(type);
        var isStub = obj["$ref"] is JsonValue reference && reference.TryGetValue<string>(out var target)
            && target.StartsWith('#') && !target.StartsWith(SchemasPointer, StringComparison.Ordinal);
        if (!isStub && context.TypeInfo.Kind != JsonTypeInfoKind.Object && !_referencedTypes.Contains(type))
        {
            _inlineSchemas[type] = obj;
            return schema;
        }

        var nullable = RemoveNullType(obj);
        if (!isStub)
        {
            _components[name] = obj;
        }
        else
        {
            _referencedTypes.Add(type);
            if (!_components.ContainsKey(name) && _inlineSchemas.TryGetValue(type, out var inline))
            {
                var stored = (JsonObject)inline.DeepClone();
                RemoveNullType(stored);
                _components[name] = stored;
            }
        }

        var componentReference = new JsonObject { ["$ref"] = SchemasPointer + EscapePointerToken(name) };
        return nullable
            ? new JsonObject { ["anyOf"] = new JsonArray(componentReference, new JsonObject { ["type"] = "null" }) }
            : componentReference;
    }

    /// <summary>Removes <c>"null"</c> from a <c>type</c> array, so the component describes the type itself; returns whether it was there.</summary>
    private static bool RemoveNullType(JsonObject schema)
    {
        if (schema["type"] is not JsonArray types)
        {
            return false;
        }

        var nullType = types.FirstOrDefault(t => t is JsonValue value && value.TryGetValue<string>(out var text) && text == "null");
        if (nullType is null)
        {
            return false;
        }

        types.Remove(nullType);
        if (types.Count == 1)
        {
            schema["type"] = types[0]!.DeepClone();
        }

        return true;
    }

    private string NameOf(Type type)
    {
        if (_names.TryGetValue(type, out var known))
        {
            return known;
        }

        var baseName = FriendlyName(type);
        var name = baseName;
        for (var i = 2; !_usedNames.Add(name); i++)
        {
            name = baseName + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        _names[type] = name;
        return name;
    }

    /// <summary>A readable component name: <c>Pet</c>, <c>PageOfPet</c>, <c>PairOfStringAndPet</c>, <c>PetArray</c>.</summary>
    internal static string FriendlyName(Type type)
    {
        if (type.IsArray)
        {
            return FriendlyName(type.GetElementType()!) + "Array";
        }

        if (!type.IsGenericType)
        {
            return type.Name;
        }

        var builder = new StringBuilder(type.Name[..type.Name.IndexOf('`', StringComparison.Ordinal)]).Append("Of");
        var arguments = type.GetGenericArguments();
        for (var i = 0; i < arguments.Length; i++)
        {
            builder.Append(i == 0 ? string.Empty : "And").Append(FriendlyName(arguments[i]));
        }

        return builder.ToString();
    }

    private static string EscapePointerToken(string token) =>
        token.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);
}
