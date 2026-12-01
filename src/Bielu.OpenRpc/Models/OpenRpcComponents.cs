using System.Text.Json.Nodes;

namespace Bielu.OpenRpc.Models;

/// <summary>
/// Components Object: reusable objects, referenced as <c>#/components/{section}/{name}</c>. An entry has no effect
/// unless something outside the components references it.
/// </summary>
public sealed class OpenRpcComponents : IOpenRpcSerializable
{
    /// <summary>Reusable JSON Schemas (draft 07).</summary>
    public IDictionary<string, JsonNode?>? Schemas { get; set; }

    /// <summary>Reusable Content Descriptors.</summary>
    public IDictionary<string, OpenRpcContentDescriptor>? ContentDescriptors { get; set; }

    /// <summary>Reusable Errors.</summary>
    public IDictionary<string, OpenRpcError>? Errors { get; set; }

    /// <summary>Reusable Links.</summary>
    public IDictionary<string, OpenRpcLink>? Links { get; set; }

    /// <summary>Reusable Examples.</summary>
    public IDictionary<string, OpenRpcExample>? Examples { get; set; }

    /// <summary>Reusable Example Pairings.</summary>
    public IDictionary<string, OpenRpcExamplePairing>? ExamplePairings { get; set; }

    /// <summary>Reusable Tags.</summary>
    public IDictionary<string, OpenRpcTag>? Tags { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject()
        .AddRawMap("schemas", Schemas)
        .AddMap("contentDescriptors", ContentDescriptors)
        .AddMap("errors", Errors)
        .AddMap("links", Links)
        .AddMap("examples", Examples)
        .AddMap("examplePairings", ExamplePairings)
        .AddMap("tags", Tags);
}
