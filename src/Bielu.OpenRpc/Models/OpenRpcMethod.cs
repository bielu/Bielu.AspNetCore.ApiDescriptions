using System.Text.Json.Nodes;

namespace Bielu.OpenRpc.Models;

/// <summary>Method Object: one JSON-RPC method the API provides.</summary>
public sealed class OpenRpcMethod : IOpenRpcSerializable, IOpenRpcExtensible
{
    /// <summary>The method name, sent as the JSON-RPC request's <c>method</c>. Unique within the document's methods.</summary>
    public required string Name { get; set; }

    /// <summary>A short summary of what the method does.</summary>
    public string? Summary { get; set; }

    /// <summary>A verbose explanation of the method's behavior. GitHub Flavored Markdown may be used.</summary>
    public string? Description { get; set; }

    /// <summary>Tags grouping the method.</summary>
    public IList<OpenRpcReferenceable<OpenRpcTag>>? Tags { get; set; }

    /// <summary>How the server expects the params; <see cref="OpenRpcParamStructure.Either"/> when absent.</summary>
    public OpenRpcParamStructure? ParamStructure { get; set; }

    /// <summary>
    /// The parameters, in order. Required, but may be empty. Names must be unique, and parameters that are not
    /// required must come after every required one.
    /// </summary>
    public required IList<OpenRpcReferenceable<OpenRpcContentDescriptor>> Params { get; set; }

    /// <summary>The result. When absent, the method may only be called as a notification.</summary>
    public OpenRpcReferenceable<OpenRpcContentDescriptor>? Result { get; set; }

    /// <summary>The application-defined errors the method may return. Codes must be unique.</summary>
    public IList<OpenRpcReferenceable<OpenRpcError>>? Errors { get; set; }

    /// <summary>Methods that can be called with values from this method's result.</summary>
    public IList<OpenRpcReferenceable<OpenRpcLink>>? Links { get; set; }

    /// <summary>Example calls of the method.</summary>
    public IList<OpenRpcReferenceable<OpenRpcExamplePairing>>? Examples { get; set; }

    /// <summary>Whether the method is deprecated; <see langword="false"/> when absent.</summary>
    public bool? Deprecated { get; set; }

    /// <summary>The servers this method is available on, overriding the document's servers.</summary>
    public IList<OpenRpcServer>? Servers { get; set; }

    /// <summary>Additional external documentation for the method.</summary>
    public OpenRpcExternalDocs? ExternalDocs { get; set; }

    /// <inheritdoc />
    public IDictionary<string, JsonNode?>? Extensions { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject { ["name"] = Name }
        .AddOptional("summary", Summary)
        .AddOptional("description", Description)
        .AddList("tags", Tags)
        .AddOptional("paramStructure", ParamStructure?.ToSpecString())
        .AddList("params", Params)
        .AddOptional("result", Result)
        .AddList("errors", Errors)
        .AddList("links", Links)
        .AddList("examples", Examples)
        .AddOptional("deprecated", Deprecated)
        .AddList("servers", Servers)
        .AddOptional("externalDocs", ExternalDocs)
        .AddExtensions(Extensions);
}

/// <summary>The <c>paramStructure</c> of a method: how the server expects the request's params.</summary>
public enum OpenRpcParamStructure
{
    /// <summary><c>either</c>: an array in the order of the method's params, or an object keyed by their names.</summary>
    Either,

    /// <summary><c>by-name</c>: an object keyed by the params' names.</summary>
    ByName,

    /// <summary><c>by-position</c>: an array in the order of the method's params.</summary>
    ByPosition,
}

/// <summary>Conversions between <see cref="OpenRpcParamStructure"/> and the strings used in a document.</summary>
public static class OpenRpcParamStructureExtensions
{
    /// <summary>Returns the string a document uses for <paramref name="value"/>, for example <c>by-name</c>.</summary>
    /// <param name="value">The value to convert.</param>
    /// <returns>The specification's string for the value.</returns>
    public static string ToSpecString(this OpenRpcParamStructure value) => value switch
    {
        OpenRpcParamStructure.Either => "either",
        OpenRpcParamStructure.ByName => "by-name",
        OpenRpcParamStructure.ByPosition => "by-position",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    /// <summary>Parses a document's <c>paramStructure</c> value.</summary>
    /// <param name="value">The string to parse; matched exactly, as field values are case-sensitive.</param>
    /// <param name="structure">The parsed value when parsing succeeds; otherwise the default value.</param>
    /// <returns><see langword="true"/> if <paramref name="value"/> is <c>either</c>, <c>by-name</c> or <c>by-position</c>.</returns>
    public static bool TryParse(string? value, out OpenRpcParamStructure structure)
    {
        structure = value switch
        {
            "by-name" => OpenRpcParamStructure.ByName,
            "by-position" => OpenRpcParamStructure.ByPosition,
            _ => OpenRpcParamStructure.Either,
        };
        return value is "either" or "by-name" or "by-position";
    }
}
