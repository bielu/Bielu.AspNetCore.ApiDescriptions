using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Scalar.Aspire;

namespace Bielu.AspNetCore.OpenRpc.Scalar.Aspire;

/// <summary>
/// Extension methods that show OpenRPC documents in a Scalar.Aspire API Reference resource.
/// </summary>
public static class ScalarOpenRpcAspireExtensions
{
    /// <summary>
    /// The default CDN URL for the published <c>@bielu/scalar-openrpc</c> plugin module. Pinned to the npm
    /// version this package was built against (an immutable jsDelivr asset; the constant is generated from
    /// the npm package.json at build time) so deployed packages always load the plugin released with them.
    /// This must be <c>dist/scalar-plugin.mjs</c>, the ES module whose default export is the plugin.
    /// </summary>
    public const string DefaultPluginUrl =
        "https://cdn.jsdelivr.net/npm/@bielu/scalar-openrpc@" + ScalarPluginBundleVersion.Value + "/dist/scalar-plugin.mjs";

    /// <summary>
    /// The default route of an OpenRPC document, with the <c>{documentName}</c> placeholder Scalar replaces with the
    /// document's name: the route <c>MapOpenRpc()</c> serves it at.
    /// </summary>
    public const string DefaultOpenRpcRoutePattern = "/openrpc/{documentName}.json";

    /// <summary>
    /// Enables the OpenRPC document type on a Scalar API Reference resource, so the documents added with
    /// <see cref="AddOpenRpcDocument{TOptions}" /> are shown as their methods next to the other API documents.
    /// </summary>
    /// <remarks>
    /// Registers the plugin through <see cref="ScalarOptions.PluginUrls" />, which Scalar loads with a dynamic
    /// <c>import()</c> before mounting; the container's own Scalar bundle stays in place. The plugin uses
    /// Scalar's plugin <c>documentTypes</c> API, first released in <c>@scalar/api-reference</c> 1.80.0, so the
    /// Scalar container image must bundle that version or later.
    /// </remarks>
    /// <param name="builder">The Scalar resource builder.</param>
    /// <param name="pluginUrl">The URL of the OpenRPC plugin module. Defaults to <see cref="DefaultPluginUrl" />.</param>
    /// <returns>The same resource builder for chaining.</returns>
    /// <example>
    /// <code>
    /// builder.AddScalarApiReference()
    ///     .WithOpenRpc()
    ///     .WithApiReference(api, options => options
    ///         .AddDocument("v1")
    ///         .AddOpenRpcDocument("v1", "Calculator"));
    /// </code>
    /// </example>
    public static IResourceBuilder<ScalarResource> WithOpenRpc(
        this IResourceBuilder<ScalarResource> builder,
        string pluginUrl = DefaultPluginUrl)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrEmpty(pluginUrl);

        builder.ApplicationBuilder.Services.Configure<ScalarAspireOptions>(
            builder.Resource.Name,
            scalarOptions => scalarOptions.AddPluginUrl(pluginUrl));

        return builder;
    }

    /// <summary>
    /// Adds an OpenRPC document as a source of an API reference, in the <c>configureOptions</c> callback of
    /// <c>WithApiReference</c>.
    /// </summary>
    /// <remarks>
    /// By default the source is the document <c>MapOpenRpc()</c> serves at <c>/openrpc/{documentName}.json</c>; give
    /// <paramref name="routePattern" /> for a document served anywhere else, such as a static file.
    /// </remarks>
    /// <typeparam name="TOptions">The Scalar options type.</typeparam>
    /// <param name="options">The API reference options being configured.</param>
    /// <param name="documentName">The document's name; it replaces the <c>{documentName}</c> placeholder in <paramref name="routePattern" />.</param>
    /// <param name="title">The title shown in Scalar's document selector. Defaults to <paramref name="documentName" />.</param>
    /// <param name="routePattern">The route the document is served from. Defaults to <see cref="DefaultOpenRpcRoutePattern" />.</param>
    /// <param name="isDefault">Whether this document is selected when the page opens.</param>
    /// <returns>The same options instance for chaining.</returns>
    /// <example>
    /// <code>
    /// builder.AddScalarApiReference()
    ///     .WithOpenRpc()
    ///     .WithApiReference(calculator, options => options
    ///         .AddOpenRpcDocument("v1", "Calculator", isDefault: true)
    ///         .AddOpenRpcDocument("legacy", "Legacy", routePattern: "/rpc/{documentName}.openrpc.json"));
    /// </code>
    /// </example>
    public static TOptions AddOpenRpcDocument<TOptions>(
        this TOptions options,
        string documentName = "v1",
        string? title = null,
        string routePattern = DefaultOpenRpcRoutePattern,
        bool isDefault = false)
        where TOptions : ScalarOptions
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(documentName);
        ArgumentException.ThrowIfNullOrEmpty(routePattern);

        return options.AddDocument(documentName, title, routePattern, isDefault);
    }
}
