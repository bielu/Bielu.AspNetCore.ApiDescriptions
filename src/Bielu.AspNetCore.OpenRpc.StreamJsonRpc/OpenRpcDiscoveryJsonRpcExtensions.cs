using Bielu.AspNetCore.OpenRpc.Extensions;
using Bielu.Spec.Shared;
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
    /// (Newtonsoft.Json, System.Text.Json, MessagePack) writes as the document's own JSON structure. Numbers are kept
    /// exact where a .NET number type can hold them; a fraction that only <see cref="decimal"/> holds exactly is
    /// returned as one, which the MessagePack formatter writes as a string. A number beyond the range of
    /// <see cref="double"/>, such as <c>1e400</c>, or so close to zero that a double holds only zero, such as
    /// <c>1e-400</c>, is returned as its JSON text in a string, since no formatter can write it as a number.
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
            JsonNodePlainObjectConverter.ToPlainObject(
                await services.GetOpenRpcDiscoveryDocumentAsync(documentName, cancellationToken).ConfigureAwait(false),
                JsonFractionPreference.Double)));

        return jsonRpc;
    }
}
