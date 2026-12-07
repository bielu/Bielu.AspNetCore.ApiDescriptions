using Bielu.AspNetCore.OpenRpc.Transformers;
using Bielu.OpenRpc.Writers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Bielu.AspNetCore.OpenRpc.Services;

/// <summary>
/// Produces a document as it leaves the app: serialized, then run through the serialized-document transformers.
/// <c>MapOpenRpc()</c>, build-time generation and the <c>rpc.discover</c> document all use this, so they agree.
/// </summary>
internal static class OpenRpcDocumentSerializer
{
    /// <summary>Serializes the document called <paramref name="documentName"/>.</summary>
    /// <exception cref="InvalidOperationException">No document of that name is registered.</exception>
    public static async Task<string> SerializeAsync(
        IServiceProvider services,
        string documentName,
        OpenRpcDocumentFormat format,
        CancellationToken cancellationToken)
    {
        var provider = services.GetKeyedService<IOpenRpcDocumentProvider>(documentName)
            ?? throw new InvalidOperationException($"No OpenRPC document named '{documentName}' is registered; call AddOpenRpc(\"{documentName}\").");
        var document = await provider.GetOpenRpcDocumentAsync(cancellationToken).ConfigureAwait(false);
        var serialized = format == OpenRpcDocumentFormat.Yaml ? OpenRpcYamlWriter.Write(document) : OpenRpcJsonWriter.Write(document);

        var options = services.GetRequiredService<IOptionsMonitor<OpenRpcOptions>>().Get(documentName);
        if (options.SerializedDocumentTransformers.Count == 0)
        {
            return serialized;
        }

        var context = new OpenRpcSerializedDocumentContext
        {
            DocumentName = documentName,
            Format = format,
            ApplicationServices = services,
        };
        foreach (var transformer in options.SerializedDocumentTransformers)
        {
            serialized = await transformer.TransformAsync(serialized, context, cancellationToken).ConfigureAwait(false);
        }

        return serialized;
    }
}
