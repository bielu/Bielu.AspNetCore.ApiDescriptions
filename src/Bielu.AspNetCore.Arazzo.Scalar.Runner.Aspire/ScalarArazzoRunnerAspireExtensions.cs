using Aspire.Hosting.ApplicationModel;
using Bielu.AspNetCore.Scalar.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Scalar.Aspire;

namespace Bielu.AspNetCore.Arazzo.Scalar.Runner.Aspire;

/// <summary>
/// Extension methods that let readers run Arazzo workflows from a Scalar.Aspire API Reference resource.
/// </summary>
public static class ScalarArazzoRunnerAspireExtensions
{
    /// <summary>
    /// The default CDN URL for the published <c>@bielu/scalar-arazzo-runner</c> plugin module. Pinned to the npm
    /// version this package was built against (an immutable jsDelivr asset; the constant is generated from
    /// the npm package.json at build time) so deployed packages always load the plugin released with them.
    /// This must be <c>dist/scalar-plugin.mjs</c>, the ES module whose default export is the plugin.
    /// </summary>
    public const string DefaultPluginUrl =
        "https://cdn.jsdelivr.net/npm/@bielu/scalar-arazzo-runner@" + ScalarPluginBundleVersion.Value + "/dist/scalar-plugin.mjs";

    /// <summary>
    /// Adds <b>Run</b> to every Arazzo workflow on a Scalar API Reference resource, and Scalar's <b>Authentication</b>
    /// section to its Arazzo documents.
    /// </summary>
    /// <remarks>
    /// Use it next to <c>WithArazzo()</c>, which renders the workflows. A run makes real calls from the reader's
    /// browser, through the container's own proxy unless <c>DisableDefaultProxy()</c> turns it off, or
    /// <see cref="ScalarArazzoRunnerAspireOptions.IgnoreProxy" /> does for the runner only.
    /// That proxy does not send cookies. Steps on Kafka channels also need
    /// <see cref="ScalarArazzoRunnerAspireOptions.BrokerPath" />.
    /// </remarks>
    /// <param name="builder">The Scalar resource builder.</param>
    /// <param name="pluginUrl">The URL of the runner's plugin module. Defaults to <see cref="DefaultPluginUrl" />.</param>
    /// <returns>The same resource builder for chaining.</returns>
    /// <example>
    /// <code>
    /// builder.AddScalarApiReference()
    ///     .WithArazzo()
    ///     .WithArazzoRunner()
    ///     .WithApiReference(api, options => options
    ///         .AddDocument("v1")
    ///         .AddArazzoDocument("v1", "Workflows"));
    /// </code>
    /// </example>
    public static IResourceBuilder<ScalarResource> WithArazzoRunner(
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
    /// Adds <b>Run</b> to every Arazzo workflow, like <see cref="WithArazzoRunner" />, with options. Use it instead of
    /// <see cref="WithArazzoRunner" />, not with it.
    /// </summary>
    /// <remarks>
    /// The plugin module reads its options from its own URL, since <see cref="ScalarOptions.PluginUrls" /> has no
    /// other way to pass them: each one set is added to the query string of
    /// <see cref="ScalarArazzoRunnerAspireOptions.PluginUrl" />.
    /// </remarks>
    /// <param name="builder">The Scalar resource builder.</param>
    /// <param name="configure">Sets the runner's options.</param>
    /// <returns>The same resource builder for chaining.</returns>
    /// <exception cref="ArgumentException">
    /// <see cref="ScalarArazzoRunnerAspireOptions.AskExtension" /> is not a specification extension (<c>x-</c> followed by a
    /// name), or <see cref="ScalarArazzoRunnerAspireOptions.BrokerPath" /> is not an absolute HTTP URL, or has a query or fragment.
    /// </exception>
    /// <example>
    /// <code>
    /// builder.AddScalarApiReference()
    ///     .WithArazzo()
    ///     .WithArazzoRunnerOptions(runner => runner.BrokerPath = "http://localhost:5000/bielu/scalar/broker");
    /// </code>
    /// </example>
    public static IResourceBuilder<ScalarResource> WithArazzoRunnerOptions(
        this IResourceBuilder<ScalarResource> builder,
        Action<ScalarArazzoRunnerAspireOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var runner = new ScalarArazzoRunnerAspireOptions();
        configure(runner);
        ArgumentException.ThrowIfNullOrEmpty(runner.PluginUrl, nameof(configure));

        // The options the module reads, by their JavaScript names; unset ones are left out.
        var moduleOptions = new List<KeyValuePair<string, string>>(ScalarPluginOptions.SpecificationExtensions(
            [(nameof(ScalarArazzoRunnerAspireOptions.AskExtension), runner.AskExtension)],
            nameof(configure)));

        if (runner.BrokerPath is { } brokerPath)
        {
            // A path would be one of the Scalar container's, which has no bridge.
            if (!Uri.TryCreate(brokerPath, UriKind.Absolute, out var url) || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException(
                    $"{nameof(ScalarArazzoRunnerAspireOptions.BrokerPath)} '{brokerPath}' is not an absolute HTTP URL: the API Reference is not served by the app the bridge is in.",
                    nameof(configure));
            }

            // The runner puts the bridge's endpoints after it, which would end up in the query or fragment.
            if (brokerPath.IndexOfAny(['?', '#']) >= 0)
            {
                throw new ArgumentException(
                    $"{nameof(ScalarArazzoRunnerAspireOptions.BrokerPath)} '{brokerPath}' has a query or fragment: it has to be the URL the endpoints of the bridge are under.",
                    nameof(configure));
            }

            moduleOptions.Add(new("brokerPath", brokerPath));
        }

        if (runner.IgnoreProxy)
        {
            moduleOptions.Add(new("ignoreProxy", "true"));
        }

        return builder.WithArazzoRunner(ScalarPluginOptions.WithQuery(runner.PluginUrl, moduleOptions));
    }
}
