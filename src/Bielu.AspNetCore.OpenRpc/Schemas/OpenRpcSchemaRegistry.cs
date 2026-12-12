using System.Diagnostics.CodeAnalysis;
using System.Reflection;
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
    private readonly NullabilityInfoContext _nullability = new();
    private readonly Dictionary<Type, string> _names = [];
    private readonly HashSet<string> _usedNames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, JsonNode?> _components = new(StringComparer.Ordinal);
    private readonly HashSet<Type> _referencedTypes = [];
    private readonly Dictionary<Type, JsonObject> _inlineSchemas = [];

    // Whether the schema hoisted at each exporter path allowed null, for the schema being exported: a stub that points
    // there carries no type of its own, so it takes its nullability from its target.
    private readonly Dictionary<string, bool> _nullableAtPath = new(StringComparer.Ordinal);

    // Whether the schema being exported keeps its own root inline rather than becoming a component.
    private bool _keepRootInline;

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

        return Export(type);
    }

    /// <summary>
    /// Preserves nullability at a method's use of a type. Generic argument annotations are absent from the CLR
    /// type, so they cannot be part of a collection schema shared with other parameters or results.
    /// </summary>
    internal JsonNode GetMethodSchema(NullabilityInfo nullability) =>
        ApplyNullability(GetSchema(nullability.Type), nullability);

    private JsonNode ApplyNullability(JsonNode schema, NullabilityInfo nullability)
    {
        var updated = ApplyCollectionNullability(schema, nullability);
        return !nullability.Type.IsValueType && nullability.ReadState == NullabilityState.Nullable
            ? AllowNull(ReferenceEquals(updated, schema) ? schema.DeepClone() : updated)
            : updated;
    }

    private JsonNode ApplyCollectionNullability(JsonNode schema, NullabilityInfo nullability)
    {
        if (schema is not JsonObject collection || (nullability.ElementType is null && nullability.GenericTypeArguments.Length == 0))
        {
            return schema;
        }

        var contract = _serializerOptions.GetTypeInfo(nullability.Type);
        var keyword = contract.Kind switch
        {
            JsonTypeInfoKind.Enumerable => "items",
            JsonTypeInfoKind.Dictionary => "additionalProperties",
            _ => null,
        };

        if (keyword is null)
        {
            return schema;
        }

        var element = nullability.ElementType ?? GetGenericElementNullability(nullability, contract);
        return element is null ? schema : ApplyCollectionItemNullability(collection, keyword, element);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075",
        Justification = "Interface metadata is optional here. When the mapping cannot be found, the serializer's schema is retained.")]
    private static NullabilityInfo? GetGenericElementNullability(NullabilityInfo collection, JsonTypeInfo contract)
    {
        // Match the generic parameter on the open interface. Two parameters can have the same closed CLR type
        // while carrying different annotations, and a derived collection can reorder its parameters.
        var definition = collection.Type.GetGenericTypeDefinition();
        // The built-in memory converters expose the single type argument as items without an enumerable interface.
        if (definition == typeof(Memory<>) || definition == typeof(ReadOnlyMemory<>))
        {
            return collection.GenericTypeArguments[0];
        }

        var parameters = definition.GetGenericArguments();
        NullabilityInfo? element = null;
        foreach (var candidate in definition.GetInterfaces().Prepend(definition))
        {
            if (!candidate.IsGenericType)
            {
                continue;
            }

            var candidateDefinition = candidate.GetGenericTypeDefinition();
            var matches = contract.Kind == JsonTypeInfoKind.Dictionary
                ? candidateDefinition == typeof(IDictionary<,>) || candidateDefinition == typeof(IReadOnlyDictionary<,>)
                : candidateDefinition == typeof(IEnumerable<>) || candidateDefinition == typeof(IAsyncEnumerable<>);
            if (!matches)
            {
                continue;
            }

            var index = Array.IndexOf(parameters, candidate.GetGenericArguments()[^1]);
            if (index < 0 || collection.GenericTypeArguments[index].Type != contract.ElementType)
            {
                continue;
            }

            var annotation = collection.GenericTypeArguments[index];
            // Multiple collection interfaces can close over the same type. Use an annotation only when its
            // parameter is unambiguous.
            if (element is not null && !ReferenceEquals(element, annotation))
            {
                return null;
            }

            element = annotation;
        }

        return element;
    }

    private JsonObject ApplyCollectionItemNullability(JsonObject schema, string keyword, NullabilityInfo element)
    {
        // A nullable reference produced by the hoister has a collection branch and a separate null branch.
        if (schema["anyOf"] is JsonArray branches && branches is [JsonObject branch, JsonObject nullBranch]
            && branch["$ref"] is not null && IsNull(nullBranch["type"]))
        {
            var updatedBranch = ApplyCollectionItemNullability(branch, keyword, element);
            if (ReferenceEquals(updatedBranch, branch))
            {
                return schema;
            }

            var updatedSchema = (JsonObject)schema.DeepClone();
            updatedSchema["anyOf"]![0] = updatedBranch;
            return updatedSchema;
        }

        var collection = schema;

        // Recursive collections may have been hoisted. Use their schema as the basis of a copy for this use,
        // leaving the component available for its other references.
        if (collection["$ref"] is JsonValue reference && reference.TryGetValue<string>(out var pointer)
            && pointer.StartsWith(SchemasPointer, StringComparison.Ordinal))
        {
            var name = pointer[SchemasPointer.Length..].Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
            if (_components.TryGetValue(name, out var target) && target is JsonObject targetCollection)
            {
                collection = targetCollection;
            }
        }

        if (collection[keyword] is not { } child)
        {
            return schema;
        }

        var updated = ApplyNullability(child, element);
        if (ReferenceEquals(updated, child))
        {
            return schema;
        }

        var copy = (JsonObject)collection.DeepClone();
        copy[keyword] = updated;
        return copy;
    }

    /// <summary>
    /// Returns the schema of one property of <paramref name="containingType"/> as that type's contract describes it,
    /// with its own converter and number handling, without making <paramref name="containingType"/> a component.
    /// </summary>
    /// <returns>The property's schema, or <see langword="null"/> when the type's schema has no such property.</returns>
    internal JsonNode? GetPropertySchema(Type containingType, string propertyName)
    {
        _keepRootInline = true;
        try
        {
            return Export(containingType) is JsonObject root && root["properties"]?[propertyName] is { } property
                ? property.DeepClone()
                : null;
        }
        finally
        {
            _keepRootInline = false;
        }
    }

    private JsonNode Export(Type type)
    {
        _nullableAtPath.Clear();
        var exporterOptions = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = TransformSchema,
        };
        return JsonSchemaExporter.GetJsonSchemaAsNode(_serializerOptions, type, exporterOptions);
    }

    /// <summary>Describes a flattened parameter using the property's item annotations.</summary>
    internal JsonNode GetPropertyTypeSchema(JsonPropertyInfo property) =>
        ApplyPropertyCollectionNullability(GetSchema(property.PropertyType), property);

    private JsonNode TransformSchema(JsonSchemaExporterContext context, JsonNode schema)
    {
        var transformed = HoistObjectSchema(context, schema);
        return context.PropertyInfo is { } property && context.TypeInfo.Type == property.PropertyType
            ? ApplyPropertyCollectionNullability(transformed, property)
            : transformed;
    }

    private JsonNode ApplyPropertyCollectionNullability(JsonNode schema, JsonPropertyInfo property)
    {
        if (property.CustomConverter is not null
            || _serializerOptions.GetTypeInfo(property.PropertyType).Kind is not (JsonTypeInfoKind.Enumerable or JsonTypeInfoKind.Dictionary))
        {
            return schema;
        }

        // The exporter sees the CLR collection type. The declaring property or field carries the item annotations.
        var nullability = property.AttributeProvider switch
        {
            PropertyInfo member => _nullability.Create(member),
            FieldInfo member => _nullability.Create(member),
            _ => null,
        };
        return nullability is null ? schema : ApplyCollectionNullability(schema, nullability);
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

        if (_keepRootInline && context.Path.Length == 0)
        {
            // A property that refers back to the root type points at its component, so that one is stored after all.
            if (_referencedTypes.Contains(context.TypeInfo.Type) && NameOf(context.TypeInfo.Type) is var rootName && !_components.ContainsKey(rootName))
            {
                var stored = (JsonObject)obj.DeepClone();
                RemoveNullType(stored);
                _components[rootName] = stored;
            }

            return schema;
        }

        // When a type occurs again within one schema, the exporter writes a '$ref' to the path of its first occurrence:
        // to an enclosing schema for a type that contains itself, or to one already finished. Moving schemas into the
        // components breaks those paths, so such a stub is replaced by a reference to the type's component. Objects
        // always get a component, stored when their schema is complete. A collection is inlined until a stub refers to
        // it (Pet.Children being a List<Pet> inside a Pet); then its inline schema, or the one still to come, is stored.
        //
        // The branches of a polymorphic type stay inline: each carries its type discriminator, so it is not the schema of
        // its type used on its own, and the branch of a non-abstract base type would take the polymorphic union's name.
        if (context.BaseTypeInfo is not null)
        {
            return schema;
        }

        var type = context.TypeInfo.Type;
        var name = NameOf(type);
        var target = obj["$ref"] is JsonValue reference && reference.TryGetValue<string>(out var text) ? text : null;
        var isStub = target is not null && target.StartsWith('#') && !target.StartsWith(SchemasPointer, StringComparison.Ordinal);
        if (!isStub && context.TypeInfo.Kind != JsonTypeInfoKind.Object && !_referencedTypes.Contains(type))
        {
            _inlineSchemas[type] = obj;
            _nullableAtPath[PointerOf(context.Path)] = AllowsNull(obj);
            return schema;
        }

        var nullable = RemoveNullType(obj) | (isStub && _nullableAtPath.GetValueOrDefault(target!));
        _nullableAtPath[PointerOf(context.Path)] = nullable;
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

    /// <summary>Returns <paramref name="schema"/>, or a schema that also allows <c>null</c> when it does not already.</summary>
    internal static JsonNode AllowNull(JsonNode schema)
    {
        if (schema is not JsonObject obj || obj.Count == 0 || AllowsNull(obj))
        {
            return schema;
        }

        if (obj["type"] is JsonValue type && type.TryGetValue<string>(out var name))
        {
            obj["type"] = new JsonArray(name, "null");
            return obj;
        }

        return new JsonObject { ["anyOf"] = new JsonArray(obj, new JsonObject { ["type"] = "null" }) };
    }

    private static bool AllowsNull(JsonObject schema) =>
        IsNull(schema["type"])
        || (schema["type"] is JsonArray types && types.Any(IsNull))
        || (schema["anyOf"] is JsonArray branches && branches.Any(b => b is JsonObject branch && AllowsNull(branch)));

    private static bool IsNull(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) && text == "null";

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

        // A type nested in a generic type is generic too, without a backtick of its own when it declares no type
        // parameters (Outer`1+Payload); its arguments are then those of the enclosing type.
        var tick = type.Name.IndexOf('`', StringComparison.Ordinal);
        var builder = new StringBuilder(tick < 0 ? type.Name : type.Name[..tick]).Append("Of");
        var arguments = type.GetGenericArguments();
        for (var i = 0; i < arguments.Length; i++)
        {
            builder.Append(i == 0 ? string.Empty : "And").Append(FriendlyName(arguments[i]));
        }

        return builder.ToString();
    }

    /// <summary>The JSON Pointer fragment the exporter uses for a schema at <paramref name="path"/>, as in its stubs' <c>$ref</c>.</summary>
    private static string PointerOf(ReadOnlySpan<string> path)
    {
        var builder = new StringBuilder("#");
        foreach (var segment in path)
        {
            builder.Append('/').Append(EscapePointerToken(segment));
        }

        return builder.ToString();
    }

    private static string EscapePointerToken(string token) =>
        token.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);
}
