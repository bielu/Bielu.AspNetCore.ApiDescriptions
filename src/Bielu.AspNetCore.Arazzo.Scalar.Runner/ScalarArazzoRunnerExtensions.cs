using Bielu.AspNetCore.AsyncApi.Scalar;
using Microsoft.AspNetCore.Routing;
using Scalar.AspNetCore;

namespace Bielu.AspNetCore.Arazzo.Scalar.Runner;

/// <summary>
/// Extension methods that let readers run Arazzo workflows from a Scalar API Reference.
/// </summary>
public static class ScalarArazzoRunnerExtensions
{
    /// <summary>The window global the runner's bundle reads its options from. It is only written when one is set.</summary>
    internal const string GlobalVariableName = "__BIELU_SCALAR_ARAZZO_RUNNER__";

    private const string BundleResourceName = "Bielu.AspNetCore.Arazzo.Scalar.Runner.plugin.js";

    /// <summary>
    /// Serves the runner's plugin bundle (the <c>@bielu/scalar-arazzo-runner</c> build) at <c>{path}/plugin.js</c>.
    /// Point <see cref="WithArazzoRunner" /> at the same <paramref name="path" />.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="path">The base path to serve the bundle from. Defaults to <see cref="ScalarArazzoRunnerDefaults.AssetsPath" />.</param>
    /// <returns>The same <see cref="IEndpointRouteBuilder" /> for chaining.</returns>
    public static IEndpointRouteBuilder MapScalarArazzoRunnerAssets(
        this IEndpointRouteBuilder endpoints,
        string path = ScalarArazzoRunnerDefaults.AssetsPath)
    {
        return endpoints.MapScalarPluginBundle(
            path,
            typeof(ScalarArazzoRunnerExtensions).Assembly,
            BundleResourceName,
            "Scalar Arazzo runner bundle was not embedded. Build the assets npm package (npm run build).");
    }

    /// <summary>
    /// Adds <b>Run</b> to every Arazzo workflow on this Scalar API Reference, and Scalar's <b>Authentication</b>
    /// section to its Arazzo documents.
    /// </summary>
    /// <remarks>
    /// Use it next to <c>WithArazzo()</c>, which renders the workflows. A run makes real calls from the reader's
    /// browser: HTTP ones directly, or through Scalar's proxy when <see cref="ScalarOptions.ProxyUrl" /> is set and Scalar's
    /// own Test Request would use it, and message broker ones through the bridge <c>MapScalarBrokerAssets()</c> serves.
    /// That proxy receives the credentials and bodies of the calls; <see cref="ScalarArazzoRunnerOptions.IgnoreProxy" />
    /// keeps them from it.
    /// </remarks>
    /// <param name="options">The Scalar options being configured.</param>
    /// <param name="assetsPath">The base path the script is served from. Defaults to <see cref="ScalarArazzoRunnerDefaults.AssetsPath" />.</param>
    /// <returns>The same <see cref="ScalarOptions" /> instance for chaining.</returns>
    /// <example>
    /// <code>
    /// app.MapScalarArazzoAssets();
    /// app.MapScalarArazzoRunnerAssets();
    /// app.MapScalarApiReference(options => options
    ///     .AddDocument("v1")
    ///     .AddArazzoDocument("v1", "Workflows")
    ///     .WithArazzo()
    ///     .WithArazzoRunner());
    /// </code>
    /// </example>
    public static ScalarOptions WithArazzoRunner(this ScalarOptions options, string assetsPath = ScalarArazzoRunnerDefaults.AssetsPath)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(assetsPath);

        return options.WithAsyncApiPluginScript(assetsPath, GlobalVariableName);
    }

    /// <summary>
    /// Adds <b>Run</b> to every Arazzo workflow, like <see cref="WithArazzoRunner" />, with options. Use it instead of
    /// <see cref="WithArazzoRunner" />, not with it.
    /// </summary>
    /// <param name="options">The Scalar options being configured.</param>
    /// <param name="configure">Sets the runner's options.</param>
    /// <returns>The same <see cref="ScalarOptions" /> instance for chaining.</returns>
    /// <example>
    /// <code>
    /// app.MapScalarApiReference(options => options
    ///     .WithProxy("https://proxy.example.com")
    ///     .WithArazzo()
    ///     .WithArazzoRunnerOptions(runner => runner.IgnoreProxy = true));
    /// </code>
    /// </example>
    public static ScalarOptions WithArazzoRunnerOptions(this ScalarOptions options, Action<ScalarArazzoRunnerOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configure);

        var runner = new ScalarArazzoRunnerOptions();
        configure(runner);
        ArgumentException.ThrowIfNullOrEmpty(runner.AssetsPath, nameof(configure));

        if (runner.IgnoreProxy)
        {
            options.HeadContent = (options.HeadContent ?? string.Empty) + $"<script>window.{GlobalVariableName} = {{\"ignoreProxy\":true}};</script>";
        }

        return options.WithArazzoRunner(runner.AssetsPath);
    }
}
