using System.Text.Json.Nodes;

namespace Bielu.OpenRpc.Models;

/// <summary>Helpers the models use to add optional fields to the object they serialize to.</summary>
internal static class JsonObjectWriterExtensions
{
    public static JsonObject AddOptional(this JsonObject obj, string name, string? value)
    {
        if (value is not null)
        {
            obj[name] = value;
        }

        return obj;
    }

    public static JsonObject AddOptional(this JsonObject obj, string name, bool? value)
    {
        if (value is not null)
        {
            obj[name] = value.Value;
        }

        return obj;
    }

    public static JsonObject AddOptional(this JsonObject obj, string name, IOpenRpcSerializable? value)
    {
        if (value is not null)
        {
            obj[name] = value.ToJsonNode();
        }

        return obj;
    }

    public static JsonObject AddOptionalRaw(this JsonObject obj, string name, JsonNode? value)
    {
        if (value is not null)
        {
            obj[name] = value.DeepClone();
        }

        return obj;
    }

    public static JsonObject AddList<T>(this JsonObject obj, string name, IEnumerable<T>? items)
        where T : IOpenRpcSerializable
    {
        if (items is not null)
        {
            obj[name] = new JsonArray(items.Select(JsonNode? (item) => item.ToJsonNode()).ToArray());
        }

        return obj;
    }

    public static JsonObject AddStrings(this JsonObject obj, string name, IEnumerable<string>? items)
    {
        if (items is not null)
        {
            obj[name] = new JsonArray(items.Select(JsonNode? (item) => item).ToArray());
        }

        return obj;
    }

    public static JsonObject AddMap<T>(this JsonObject obj, string name, IDictionary<string, T>? map)
        where T : IOpenRpcSerializable
    {
        if (map is not null)
        {
            var target = new JsonObject();
            foreach (var (key, value) in map)
            {
                target[key] = value.ToJsonNode();
            }

            obj[name] = target;
        }

        return obj;
    }

    public static JsonObject AddRawMap(this JsonObject obj, string name, IDictionary<string, JsonNode?>? map)
    {
        if (map is not null)
        {
            var target = new JsonObject();
            foreach (var (key, value) in map)
            {
                target[key] = value?.DeepClone();
            }

            obj[name] = target;
        }

        return obj;
    }

    public static JsonObject AddExtensions(this JsonObject obj, IDictionary<string, JsonNode?>? extensions)
    {
        if (extensions is not null)
        {
            foreach (var (key, value) in extensions)
            {
                obj[key] = value?.DeepClone();
            }
        }

        return obj;
    }
}
