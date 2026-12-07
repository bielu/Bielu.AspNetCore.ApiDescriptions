using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Bielu.AspNetCore.OpenRpc.Methods;
using Bielu.AspNetCore.OpenRpc.Schemas;
using Bielu.AspNetCore.OpenRpc.Transformers;
using Bielu.OpenRpc;
using Bielu.OpenRpc.Models;
using Bielu.OpenRpc.Readers;
using Bielu.OpenRpc.Validation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Bielu.AspNetCore.OpenRpc.Services;

/// <summary>Gives access to an app's OpenRPC document at runtime.</summary>
public interface IOpenRpcDocumentProvider
{
    /// <summary>Gets the document, building and caching it on first use.</summary>
    /// <param name="cancellationToken">The cancellation token to use.</param>
    /// <returns>The document. Callers must not modify it, as it is shared.</returns>
    /// <exception cref="OpenRpcDocumentValidationException">The document built from the options breaks the specification.</exception>
    Task<OpenRpcDocument> GetOpenRpcDocumentAsync(CancellationToken cancellationToken = default);
}

/// <summary>Builds and caches the OpenRPC document of one keyed document name.</summary>
internal sealed class OpenRpcDocumentService(
    [ServiceKey] string documentName,
    IOptionsMonitor<OpenRpcOptions> optionsMonitor,
    IServiceProvider services) : IOpenRpcDocumentProvider
{
    private readonly SemaphoreSlim _buildLock = new(1, 1);
    private OpenRpcDocument? _cached;

    public async Task<OpenRpcDocument> GetOpenRpcDocumentAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_cached is not null)
        {
            return _cached;
        }

        await _buildLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return _cached ??= await BuildAsync(optionsMonitor.Get(documentName), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _buildLock.Release();
        }
    }

    private async Task<OpenRpcDocument> BuildAsync(OpenRpcOptions options, CancellationToken cancellationToken)
    {
        // This service is a singleton, so its provider is the root one: a scope lets method providers and transformers
        // use scoped services, and releases them, sync or async, once the document is built.
        await using var scope = services.CreateAsyncScope();
        var scopedServices = scope.ServiceProvider;

        var schemas = new OpenRpcSchemaRegistry(SchemaSerializerOptions(options));
        var providerContext = new OpenRpcMethodProviderContext
        {
            DocumentName = options.DocumentName,
            ApplicationServices = scopedServices,
            Schemas = schemas,
        };

        var methods = new List<OpenRpcReferenceable<OpenRpcMethod>>();
        foreach (var provider in options.MethodProviders)
        {
            foreach (var method in await provider.GetMethodsAsync(providerContext, cancellationToken).ConfigureAwait(false))
            {
                methods.Add(method);
            }
        }

        var draft = new OpenRpcDocument
        {
            OpenRpc = options.Version.ToVersionString(),
            Info = options.Info ?? new OpenRpcInfo
            {
                Title = scopedServices.GetService<IHostEnvironment>() is { } environment
                    ? $"{environment.ApplicationName} | {options.DocumentName}"
                    : options.DocumentName,
                Version = OpenRpcDefaults.DefaultInfoVersion,
            },
            Servers = options.Servers.Count > 0 ? [.. options.Servers] : null,
            ExternalDocs = options.ExternalDocs,
            Methods = methods,
            Components = schemas.Components.Count > 0 ? new OpenRpcComponents { Schemas = schemas.Components } : null,
        };

        // The draft shares objects with the options. Transformers get a copy, so one that changed it and then threw
        // cannot leave its change in the options for the next attempt.
        var document = OpenRpcStringReader.Read(draft.ToJsonNode().ToJsonString()).Document!;

        var context = new OpenRpcDocumentTransformerContext { DocumentName = options.DocumentName, ApplicationServices = scopedServices };
        foreach (var transformer in options.DocumentTransformers)
        {
            await transformer.TransformAsync(document, context, cancellationToken).ConfigureAwait(false);
        }

        var errors = OpenRpcValidator.Validate(document).Where(d => !d.IsWarning).ToList();
        if (errors.Count > 0)
        {
            throw new OpenRpcDocumentValidationException(options.DocumentName, errors);
        }

        return document;
    }

    /// <summary>
    /// The options schemas are generated with. The exporter makes the options it is given read-only and needs a
    /// <see cref="JsonSerializerOptions.TypeInfoResolver"/>, which serialization would otherwise fill in on first use,
    /// so the app's options are copied unless they are already read-only, and get the reflection-based resolver when they
    /// have none.
    /// </summary>
    /// <exception cref="InvalidOperationException">The options have no resolver and reflection-based serialization is disabled.</exception>
    [UnconditionalSuppressMessage("Trimming", "IL2026",
        Justification = "The reflection-based resolver is used only when reflection-based serialization is enabled, which this checks.")]
    [UnconditionalSuppressMessage("AOT", "IL3050",
        Justification = "The reflection-based resolver is used only when reflection-based serialization is enabled, which this checks.")]
    private static JsonSerializerOptions SchemaSerializerOptions(OpenRpcOptions options)
    {
        if (options.SerializerOptions is not { } configured)
        {
            return DefaultSerializerOptions(options.DocumentName);
        }

        if (configured.IsReadOnly)
        {
            return configured;
        }

        var copy = new JsonSerializerOptions(configured);
        if (copy.TypeInfoResolver is null)
        {
            copy.TypeInfoResolver = JsonSerializer.IsReflectionEnabledByDefault
                ? new DefaultJsonTypeInfoResolver()
                : throw ReflectionDisabled(options.DocumentName);
        }

        copy.MakeReadOnly();
        return copy;
    }

    /// <summary>
    /// The web defaults without <see cref="JsonSerializerOptions.NumberHandling"/>'s reading of numbers from strings, which
    /// would describe every number as <c>["string", "integer"]</c>; JSON-RPC servers send numbers as numbers.
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Only created through DefaultSerializerOptions, which checks reflection is enabled.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Only created through DefaultSerializerOptions, which checks reflection is enabled.")]
    private static readonly Lazy<JsonSerializerOptions> StrictWebOptions = new(() =>
    {
        var options = new JsonSerializerOptions(JsonSerializerOptions.Web) { NumberHandling = JsonNumberHandling.Strict };
        options.MakeReadOnly();
        return options;
    });

    /// <summary>The reflection-based web defaults, for an app that configured no <see cref="OpenRpcOptions.SerializerOptions"/>.</summary>
    /// <exception cref="InvalidOperationException">Reflection-based serialization is disabled, as under Native AOT.</exception>
    [UnconditionalSuppressMessage("Trimming", "IL2026",
        Justification = "Used only when reflection-based serialization is enabled; under Native AOT the app must set SerializerOptions, which this checks.")]
    [UnconditionalSuppressMessage("AOT", "IL3050",
        Justification = "Used only when reflection-based serialization is enabled; under Native AOT the app must set SerializerOptions, which this checks.")]
    private static JsonSerializerOptions DefaultSerializerOptions(string documentName) =>
        JsonSerializer.IsReflectionEnabledByDefault
            ? StrictWebOptions.Value
            : throw ReflectionDisabled(documentName);

    private static InvalidOperationException ReflectionDisabled(string documentName) => new(
        $"Reflection-based JSON serialization is disabled, so the OpenRPC document '{documentName}' needs OpenRpcOptions.SerializerOptions with a source-generated TypeInfoResolver to generate schemas.");
}

/// <summary>Thrown when the OpenRPC document built from an app's options breaks the specification.</summary>
public sealed class OpenRpcDocumentValidationException : InvalidOperationException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="documentName">The name of the document.</param>
    /// <param name="errors">The validation errors.</param>
    public OpenRpcDocumentValidationException(string documentName, IReadOnlyList<OpenRpcDiagnostic> errors)
        : base($"The OpenRPC document '{documentName}' is not valid:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}")
    {
        DocumentName = documentName;
        Errors = errors;
    }

    /// <summary>The name of the document.</summary>
    public string DocumentName { get; }

    /// <summary>The validation errors.</summary>
    public IReadOnlyList<OpenRpcDiagnostic> Errors { get; }
}
