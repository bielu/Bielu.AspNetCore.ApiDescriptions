namespace Bielu.AspNetCore.Arazzo.Scalar.Runner;

/// <summary>
/// Options of the Arazzo runner in a Scalar API Reference, set with
/// <see cref="ScalarArazzoRunnerExtensions.WithArazzoRunnerOptions" />.
/// </summary>
public sealed class ScalarArazzoRunnerOptions
{
    /// <summary>The base path the runner's script is served from. Defaults to <see cref="ScalarArazzoRunnerDefaults.AssetsPath" />.</summary>
    public string AssetsPath { get; set; } = ScalarArazzoRunnerDefaults.AssetsPath;

    /// <summary>
    /// Whether steps call the APIs from the reader's browser itself, also when Scalar has a proxy
    /// (<see cref="global::Scalar.AspNetCore.ScalarOptions.ProxyUrl" />) for its Test Request. Set it when that proxy may not receive
    /// the credentials and bodies of workflow calls. The APIs then have to allow the page with CORS. Defaults to <see langword="false" />.
    /// </summary>
    public bool IgnoreProxy { get; set; }
}
