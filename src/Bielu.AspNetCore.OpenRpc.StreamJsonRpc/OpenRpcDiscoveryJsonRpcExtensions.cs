using System.Text.Json;
using System.Text.Json.Nodes;
using Bielu.AspNetCore.OpenRpc.Extensions;
using StreamJsonRpc;

namespace Bielu.AspNetCore.OpenRpc.StreamJsonRpc;

/// <summary>Adds the OpenRPC service discovery method, <c>rpc.discover</c>, to a StreamJsonRpc connection.</summary>
public static class OpenRpcDiscoveryJsonRpcExtensions
{
    /// <summary>
    /// Adds <c>rpc.discover</c> to <paramref name="jsonRpc"/>, returning the OpenRPC document <c>MapOpenRpc()</c> serves.
    /// Call it before <see cref="JsonRpc.StartListening"/>.
    /// </summary>
    /// <param name="jsonRpc">The connection.</param>
    /// <param name="services">The application services the document is resolved from.</param>
    /// <param name="documentName">The name of the OpenRPC document describing this connection.</param>
    /// <returns>The connection, for chaining.</returns>
    /// <remarks>
    /// The document is returned as plain dictionaries, lists and values, which every StreamJsonRpc formatter
    /// (Newtonsoft.Json, System.Text.Json, MessagePack) writes as the document's own JSON structure.
    /// </remarks>
    /// <example>
    /// <code>
    /// var jsonRpc = new JsonRpc(new WebSocketMessageHandler(socket));
    /// jsonRpc.AddLocalRpcTarget(calculator);
    /// jsonRpc.AddOpenRpcDiscovery(app.Services);
    /// jsonRpc.StartListening();
    /// </code>
    /// </example>
    public static JsonRpc AddOpenRpcDiscovery(this JsonRpc jsonRpc, IServiceProvider services, string documentName = OpenRpcDefaults.DefaultDocumentName)
    {
        ArgumentNullException.ThrowIfNull(jsonRpc);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentName);

        jsonRpc.AddLocalRpcMethod(OpenRpcDiscoveryExtensions.DiscoverMethodName, new Func<CancellationToken, Task<object?>>(async cancellationToken =>
            ToPlainObject(await services.GetOpenRpcDiscoveryDocumentAsync(documentName, cancellationToken).ConfigureAwait(false))));

        return jsonRpc;
    }

    /// <summary>Converts a JSON tree to dictionaries, lists and primitive values with the same structure.</summary>
    internal static object? ToPlainObject(JsonNode? node) => node switch
    {
        JsonObject obj => obj.ToDictionary(property => property.Key, property => ToPlainObject(property.Value)),
        JsonArray array => array.Select(ToPlainObject).ToList(),
        JsonValue value => value.GetValueKind() switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when value.TryGetValue<long>(out var integer) => integer,
            JsonValueKind.Number when value.TryGetValue<ulong>(out var unsigned) => unsigned,
            // Not decimal, which MessagePack writes as a string.
            JsonValueKind.Number => value.GetValue<double>(),
            JsonValueKind.String => value.GetValue<string>(),
            _ => null,
        },
        _ => null,
    };
}
