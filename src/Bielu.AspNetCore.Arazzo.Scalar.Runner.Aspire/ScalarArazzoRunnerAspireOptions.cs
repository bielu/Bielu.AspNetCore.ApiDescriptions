namespace Bielu.AspNetCore.Arazzo.Scalar.Runner.Aspire;

/// <summary>
/// Options of the Arazzo runner in a Scalar.Aspire API Reference resource, set with
/// <see cref="ScalarArazzoRunnerAspireExtensions.WithArazzoRunnerOptions" />. They mirror those of
/// <c>createArazzoRunnerPlugin</c> in <c>@bielu/scalar-arazzo-runner</c>.
/// </summary>
public sealed class ScalarArazzoRunnerAspireOptions
{
    /// <summary>
    /// The URL of the runner's plugin module. Defaults to <see cref="ScalarArazzoRunnerAspireExtensions.DefaultPluginUrl" />.
    /// The options are added to its query string; its other query parameters and its fragment are kept.
    /// </summary>
    public string PluginUrl { get; set; } = ScalarArazzoRunnerAspireExtensions.DefaultPluginUrl;

    /// <summary>
    /// Where the app serves the broker bridge (<c>MapScalarBrokerAssets()</c>), for steps on Kafka channels, such as
    /// <c>http://localhost:5000/bielu/scalar/broker</c>. The API Reference runs in a container of its own, so this has to
    /// be an absolute URL the reader's browser can reach, without a query or fragment, and the app has to allow the page with
    /// CORS. When unset, only steps over HTTP can run.
    /// </summary>
    public string? BrokerPath { get; set; }

    /// <summary>
    /// The specification extension a step asks the reader for inputs with, during the run. Defaults to <c>x-ask</c>.
    /// Must start with <c>x-</c>.
    /// </summary>
    public string? AskExtension { get; set; }

    /// <summary>
    /// Whether steps call the APIs from the reader's browser itself, and not through the container's proxy, which Scalar's own
    /// Test Request keeps using. Set it when that proxy may not receive the credentials and bodies of workflow calls. The APIs
    /// then have to be reachable from the browser and allow the page with CORS. Defaults to <see langword="false" />.
    /// </summary>
    public bool IgnoreProxy { get; set; }
}
