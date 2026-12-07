using Bielu.AspNetCore.ApiDescriptions;
using Bielu.AspNetCore.OpenRpc.Transformers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Bielu.AspNetCore.OpenRpc.Services;

/// <summary>A document name registered with <c>AddOpenRpc</c>.</summary>
internal sealed record NamedOpenRpcDocument(string DocumentName);

/// <summary>Lists and writes the app's OpenRPC documents for build-time generation (<c>dotnet getdocument</c>).</summary>
/// <remarks>The output is the JSON <c>MapOpenRpc()</c> serves, including serialized-document transformers.</remarks>
internal sealed class OpenRpcBuildTimeDocumentSource(
    IServiceProvider serviceProvider,
    IEnumerable<NamedOpenRpcDocument> documents,
    IOptionsMonitor<OpenRpcOptions> optionsMonitor) : IBuildTimeDocumentSource
{
    /// <summary>The <see cref="Kind"/> of OpenRPC documents, also stamped on the <c>MapOpenRpc()</c> endpoint.</summary>
    internal const string DocumentKind = "OpenRPC";

    public string Kind => DocumentKind;

    public string NamePrefix => "openrpc-";

    // Named after AsyncAPI (0) and Arazzo (100), so an OpenRPC document colliding with one of theirs is the one prefixed.
    public int Order => 200;

    public IEnumerable<BuildTimeDocument> GetDocuments() =>
        documents.Select(d => d.DocumentName).Distinct(StringComparer.Ordinal).Select(name =>
        {
            var configured = optionsMonitor.Get(name).BuildTimeDocumentName;
            return new BuildTimeDocument(name, string.IsNullOrWhiteSpace(configured) ? null : configured);
        });

    public async Task GenerateAsync(string documentName, TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(documentName);
        ArgumentNullException.ThrowIfNull(writer);

        // A scope, as MapOpenRpc gives transformers the request's services.
        await using var scope = serviceProvider.CreateAsyncScope();
        var serialized = await OpenRpcDocumentSerializer.SerializeAsync(
            scope.ServiceProvider, documentName.ToLowerInvariant(), OpenRpcDocumentFormat.Json, CancellationToken.None);

        if (string.IsNullOrWhiteSpace(serialized))
        {
            throw new InvalidOperationException($"The OpenRPC document '{documentName}' serialized to an empty document.");
        }

        await writer.WriteAsync(serialized);
    }
}
