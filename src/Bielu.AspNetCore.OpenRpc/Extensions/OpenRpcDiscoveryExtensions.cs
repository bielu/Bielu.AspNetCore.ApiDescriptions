using System.Text.Json.Nodes;
using Bielu.AspNetCore.OpenRpc.Services;
using Bielu.AspNetCore.OpenRpc.Transformers;
using Microsoft.Extensions.DependencyInjection;

namespace Bielu.AspNetCore.OpenRpc.Extensions;

/// <summary>Supports the OpenRPC service discovery method, <c>rpc.discover</c>.</summary>
public static class OpenRpcDiscoveryExtensions
{
    /// <summary>The name of the service discovery method the OpenRPC Specification defines.</summary>
    public const string DiscoverMethodName = "rpc.discover";

    /// <summary>
    /// Returns the OpenRPC document to answer <c>rpc.discover</c> with: the document <c>MapOpenRpc()</c> serves,
    /// including its serialized-document transformers.
    /// </summary>
    /// <param name="services">The application or request services.</param>
    /// <param name="documentName">The document's name.</param>
    /// <param name="cancellationToken">The cancellation token to use.</param>
    /// <returns>The document, as a new tree the JSON-RPC server can return as the method's result.</returns>
    /// <exception cref="InvalidOperationException">No document of that name is registered.</exception>
    /// <example>
    /// <code>
    /// public sealed class Calculator(IServiceProvider services)
    /// {
    ///     [OpenRpcMethod("rpc.discover")]
    ///     public Task&lt;JsonNode&gt; DiscoverAsync(CancellationToken cancellationToken) =>
    ///         services.GetOpenRpcDiscoveryDocumentAsync(cancellationToken: cancellationToken);
    /// }
    /// </code>
    /// </example>
    public static async Task<JsonNode> GetOpenRpcDiscoveryDocumentAsync(
        this IServiceProvider services,
        string documentName = OpenRpcDefaults.DefaultDocumentName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentName);

        // A scope, as MapOpenRpc and build-time generation give transformers: the caller may pass the root provider.
        await using var scope = services.CreateAsyncScope();
        var serialized = await OpenRpcDocumentSerializer.SerializeAsync(
            scope.ServiceProvider, documentName.ToLowerInvariant(), OpenRpcDocumentFormat.Json, cancellationToken).ConfigureAwait(false);
        return JsonNode.Parse(serialized)!;
    }
}
