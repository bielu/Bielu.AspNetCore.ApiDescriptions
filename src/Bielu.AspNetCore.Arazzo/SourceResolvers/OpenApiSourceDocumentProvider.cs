using Bielu.Arazzo.Models;
using Bielu.AspNetCore.Arazzo.Validation;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Bielu.AspNetCore.Arazzo.SourceResolvers;

/// <summary>Supplies the OpenAPI documents this app registered with <c>AddOpenApi</c>.</summary>
internal sealed class OpenApiSourceDocumentProvider(IServiceProvider serviceProvider) : IArazzoSourceDocumentProvider
{
    public string SourceType => ArazzoSourceDescriptionType.OpenApi.Value;

    public async ValueTask<object?> GetDocumentAsync(string documentName, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documentName);

        // Registration is checked separately: on ASP.NET Core 11 the keyed lookup alone succeeds for any name.
        var provider = OpenApiDocumentRegistrations.IsRegistered(serviceProvider, documentName)
            ? serviceProvider.GetKeyedService<IOpenApiDocumentProvider>(documentName)
            : null;
        if (provider is null)
        {
            return null;
        }

        var document = await provider.GetOpenApiDocumentAsync(cancellationToken).ConfigureAwait(false);

        // Resolved as MapOpenApi serves it, at its version, so a step passes only if it resolves in what is served.
        // The snapshot is taken once here, so a validation pass serializes each source once, not once per step.
        if (serviceProvider.GetService<IOptionsMonitor<OpenApiOptions>>() is { } options)
        {
            OpenApiSourceResolver.RecordServedDocument(document, options.Get(documentName).OpenApiVersion);
        }

        return document;
    }
}
