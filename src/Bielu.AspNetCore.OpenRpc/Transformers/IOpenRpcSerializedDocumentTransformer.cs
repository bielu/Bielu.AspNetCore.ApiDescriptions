namespace Bielu.AspNetCore.OpenRpc.Transformers;

/// <summary>The format an OpenRPC document was serialized in, and must be returned in.</summary>
public enum OpenRpcDocumentFormat
{
    /// <summary>JSON.</summary>
    Json,

    /// <summary>YAML.</summary>
    Yaml,
}

/// <summary>The context an <see cref="IOpenRpcSerializedDocumentTransformer"/> runs in.</summary>
public sealed class OpenRpcSerializedDocumentContext
{
    /// <summary>The name of the document, lowercased.</summary>
    public required string DocumentName { get; init; }

    /// <summary>The format the document is in. A transformer that parses it must return the same format.</summary>
    public required OpenRpcDocumentFormat Format { get; init; }

    /// <summary>The services of the current request, or of a scope created for build-time generation or discovery.</summary>
    public required IServiceProvider ApplicationServices { get; init; }
}

/// <summary>
/// Rewrites an OpenRPC document after it is serialized, on the text clients receive. Every way a document leaves the
/// app goes through these: <c>MapOpenRpc()</c>, build-time generation, and the <c>rpc.discover</c> document.
/// </summary>
/// <remarks>
/// The motivating case is an OpenAPI Overlay, whose JSONPath targets work on the serialized form. Transformers run in
/// registration order, each on the output of the one before.
/// </remarks>
public interface IOpenRpcSerializedDocumentTransformer
{
    /// <summary>Transforms the serialized document.</summary>
    /// <param name="document">The document, in <see cref="OpenRpcSerializedDocumentContext.Format"/>.</param>
    /// <param name="context">The context of the document.</param>
    /// <param name="cancellationToken">The cancellation token to use.</param>
    /// <returns>The transformed document, in the same format.</returns>
    ValueTask<string> TransformAsync(string document, OpenRpcSerializedDocumentContext context, CancellationToken cancellationToken);
}

/// <summary>An <see cref="IOpenRpcSerializedDocumentTransformer"/> backed by a delegate.</summary>
internal sealed class DelegateOpenRpcSerializedDocumentTransformer(
    Func<string, OpenRpcSerializedDocumentContext, CancellationToken, ValueTask<string>> transformer) : IOpenRpcSerializedDocumentTransformer
{
    public ValueTask<string> TransformAsync(string document, OpenRpcSerializedDocumentContext context, CancellationToken cancellationToken)
        => transformer(document, context, cancellationToken);
}
