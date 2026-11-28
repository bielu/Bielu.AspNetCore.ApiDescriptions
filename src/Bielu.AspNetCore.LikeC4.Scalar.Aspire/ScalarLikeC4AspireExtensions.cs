using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Scalar.Aspire;

namespace Bielu.AspNetCore.LikeC4.Scalar.Aspire;

/// <summary>
/// Extension methods that draw LikeC4 architecture models in a Scalar.Aspire API Reference resource.
/// </summary>
public static class ScalarLikeC4AspireExtensions
{
    /// <summary>
    /// The default CDN URL for the published <c>@bielu/scalar-likec4</c> plugin module. Pinned to the npm
    /// version this package was built against (an immutable jsDelivr asset; the constant is generated from
    /// the npm package.json at build time) so deployed packages always load the plugin released with them.
    /// This must be <c>dist/scalar-plugin.mjs</c>, the ES module whose default export is the plugin.
    /// </summary>
    public const string DefaultPluginUrl =
        "https://cdn.jsdelivr.net/npm/@bielu/scalar-likec4@" + ScalarPluginBundleVersion.Value + "/dist/scalar-plugin.mjs";

    /// <summary>
    /// The default route of a LikeC4 model, with the <c>{documentName}</c> placeholder Scalar replaces with the
    /// model's name: the file <c>likec4 export json</c> wrote, served as a static file.
    /// </summary>
    public const string DefaultLikeC4RoutePattern = "/{documentName}.likec4.json";

    /// <summary>
    /// Enables the LikeC4 document type on a Scalar API Reference resource, so the models added with
    /// <see cref="AddLikeC4Document{TOptions}" /> are drawn as their views next to the API documents they describe.
    /// </summary>
    /// <remarks>
    /// Registers the plugin through <see cref="ScalarOptions.PluginUrls" />, which Scalar loads with a dynamic
    /// <c>import()</c> before mounting; the container's own Scalar bundle stays in place. The plugin uses
    /// Scalar's plugin <c>documentTypes</c> API, first released in <c>@scalar/api-reference</c> 1.80.0, so the
    /// Scalar container image must bundle that version or later.
    /// </remarks>
    /// <param name="builder">The Scalar resource builder.</param>
    /// <param name="pluginUrl">The URL of the LikeC4 plugin module. Defaults to <see cref="DefaultPluginUrl" />.</param>
    /// <returns>The same resource builder for chaining.</returns>
    /// <example>
    /// <code>
    /// builder.AddScalarApiReference()
    ///     .WithLikeC4()
    ///     .WithApiReference(api, options => options
    ///         .AddDocument("v1")
    ///         .AddLikeC4Document("architecture", "Architecture"));
    /// </code>
    /// </example>
    public static IResourceBuilder<ScalarResource> WithLikeC4(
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
    /// Adds a LikeC4 model, the JSON <c>likec4 export json</c> writes, as a source of an API reference, in the
    /// <c>configureOptions</c> callback of <c>WithApiReference</c>.
    /// </summary>
    /// <typeparam name="TOptions">The Scalar options type.</typeparam>
    /// <param name="options">The API reference options being configured.</param>
    /// <param name="documentName">The model's name; it replaces the <c>{documentName}</c> placeholder in <paramref name="routePattern" />.</param>
    /// <param name="title">The title shown in Scalar's document selector. Defaults to <paramref name="documentName" />.</param>
    /// <param name="routePattern">The route the model is served from. Defaults to <see cref="DefaultLikeC4RoutePattern" />.</param>
    /// <param name="isDefault">Whether this model is selected when the page opens.</param>
    /// <returns>The same options instance for chaining.</returns>
    public static TOptions AddLikeC4Document<TOptions>(
        this TOptions options,
        string documentName = "architecture",
        string? title = null,
        string routePattern = DefaultLikeC4RoutePattern,
        bool isDefault = false)
        where TOptions : ScalarOptions
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(documentName);
        ArgumentException.ThrowIfNullOrEmpty(routePattern);

        return options.AddDocument(documentName, title, routePattern, isDefault);
    }
}
