using Bielu.AspNetCore.ApiDescriptions;
using Bielu.AspNetCore.OpenRpc.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Bielu.AspNetCore.OpenRpc.Extensions;

/// <summary>OpenRPC methods for <see cref="IServiceCollection"/>.</summary>
public static class OpenRpcServiceCollectionExtensions
{
    /// <summary>Registers the default OpenRPC document, <c>v1</c>.</summary>
    /// <param name="services">The services.</param>
    /// <returns>The services, for chaining.</returns>
    public static IServiceCollection AddOpenRpc(this IServiceCollection services)
        => services.AddOpenRpc(OpenRpcDefaults.DefaultDocumentName, _ => { });

    /// <summary>Registers the default OpenRPC document, <c>v1</c>.</summary>
    /// <param name="services">The services.</param>
    /// <param name="configureOptions">Configures the document.</param>
    /// <returns>The services, for chaining.</returns>
    public static IServiceCollection AddOpenRpc(this IServiceCollection services, Action<OpenRpcOptions> configureOptions)
        => services.AddOpenRpc(OpenRpcDefaults.DefaultDocumentName, configureOptions);

    /// <summary>Registers an OpenRPC document.</summary>
    /// <param name="services">The services.</param>
    /// <param name="documentName">The document's name, used in its route and its build-time file name. Lowercased.</param>
    /// <returns>The services, for chaining.</returns>
    public static IServiceCollection AddOpenRpc(this IServiceCollection services, string documentName)
        => services.AddOpenRpc(documentName, _ => { });

    /// <summary>Registers an OpenRPC document.</summary>
    /// <param name="services">The services.</param>
    /// <param name="documentName">The document's name, used in its route and its build-time file name. Lowercased.</param>
    /// <param name="configureOptions">Configures the document.</param>
    /// <returns>The services, for chaining.</returns>
    /// <example>
    /// <code>
    /// builder.Services.AddOpenRpc("calculator", options => options.AddMethods&lt;Calculator&gt;());
    /// </code>
    /// </example>
    public static IServiceCollection AddOpenRpc(this IServiceCollection services, string documentName, Action<OpenRpcOptions> configureOptions)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentName);
        ArgumentNullException.ThrowIfNull(configureOptions);

        // The name is both a case-insensitive route value and a case-sensitive key, as for AddAsyncApi and AddArazzo.
        var lowercasedDocumentName = documentName.ToLowerInvariant();

        services.AddKeyedSingleton<IOpenRpcDocumentProvider, OpenRpcDocumentService>(lowercasedDocumentName);
        services.AddSingleton(new NamedOpenRpcDocument(lowercasedDocumentName));
        services.AddBuildTimeDocumentSource<OpenRpcBuildTimeDocumentSource>();
        services.Configure<OpenRpcOptions>(lowercasedDocumentName, options =>
        {
            options.DocumentName = lowercasedDocumentName;
            configureOptions(options);
        });

        return services;
    }
}
