using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Bielu.OpenRpc.Models;
using Microsoft.Extensions.DependencyInjection;

namespace Bielu.AspNetCore.OpenRpc.Transformers;

/// <summary>The context an <see cref="IOpenRpcDocumentTransformer"/> runs in.</summary>
public sealed class OpenRpcDocumentTransformerContext
{
    /// <summary>The name of the document, lowercased.</summary>
    public required string DocumentName { get; init; }

    /// <summary>The application services.</summary>
    public required IServiceProvider ApplicationServices { get; init; }
}

/// <summary>
/// Modifies an OpenRPC document on its object model after it is built from the options and <em>before</em> it is
/// validated, so whatever a transformer adds is validated like the rest.
/// </summary>
/// <remarks>
/// Transformers run once per document, in registration order, when the document is first built; the result is
/// cached. To rewrite the serialized text instead, as an OpenAPI Overlay does, use
/// <see cref="IOpenRpcSerializedDocumentTransformer"/>.
/// </remarks>
/// <example>
/// <code>
/// options.AddDocumentTransformer((document, context, cancellationToken) =>
/// {
///     document.Info.Description = "Calculator over JSON-RPC.";
///     return Task.CompletedTask;
/// });
/// </code>
/// </example>
public interface IOpenRpcDocumentTransformer
{
    /// <summary>Transforms the document.</summary>
    /// <param name="document">The document to modify.</param>
    /// <param name="context">The context of the document.</param>
    /// <param name="cancellationToken">The cancellation token to use.</param>
    /// <returns>The task representing the operation.</returns>
    Task TransformAsync(OpenRpcDocument document, OpenRpcDocumentTransformerContext context, CancellationToken cancellationToken);
}

/// <summary>An <see cref="IOpenRpcDocumentTransformer"/> backed by a delegate.</summary>
internal sealed class DelegateOpenRpcDocumentTransformer(
    Func<OpenRpcDocument, OpenRpcDocumentTransformerContext, CancellationToken, Task> transformer) : IOpenRpcDocumentTransformer
{
    public Task TransformAsync(OpenRpcDocument document, OpenRpcDocumentTransformerContext context, CancellationToken cancellationToken)
        => transformer(document, context, cancellationToken);
}

/// <summary>An <see cref="IOpenRpcDocumentTransformer"/> registered by type, created from the application services for each run and disposed after.</summary>
internal sealed class TypeBasedOpenRpcDocumentTransformer : IOpenRpcDocumentTransformer
{
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
    private readonly Type _transformerType;
    private readonly ObjectFactory _factory;

    internal TypeBasedOpenRpcDocumentTransformer([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type transformerType)
    {
        _transformerType = transformerType;
        _factory = ActivatorUtilities.CreateFactory(_transformerType, []);
    }

    public async Task TransformAsync(OpenRpcDocument document, OpenRpcDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        var transformer = _factory.Invoke(context.ApplicationServices, []) as IOpenRpcDocumentTransformer;
        Debug.Assert(transformer is not null, $"The type {_transformerType} does not implement {nameof(IOpenRpcDocumentTransformer)}.");
        try
        {
            await transformer.TransformAsync(document, context, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (transformer is IAsyncDisposable asyncDisposable)
            {
                await asyncDisposable.DisposeAsync().ConfigureAwait(false);
            }
            else if (transformer is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
    }
}
