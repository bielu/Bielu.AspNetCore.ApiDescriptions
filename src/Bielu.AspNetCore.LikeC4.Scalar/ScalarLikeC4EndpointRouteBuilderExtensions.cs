using Bielu.AspNetCore.AsyncApi.Scalar;
using Microsoft.AspNetCore.Routing;

namespace Bielu.AspNetCore.LikeC4.Scalar;

/// <summary>
/// Endpoint mapping for the embedded Scalar LikeC4 bundle.
/// </summary>
public static class ScalarLikeC4EndpointRouteBuilderExtensions
{
    private const string BundleResourceName = "Bielu.AspNetCore.LikeC4.Scalar.plugin.js";

    /// <summary>
    /// Serves the LikeC4 plugin bundle (the <c>@bielu/scalar-likec4</c> build) at
    /// <c>{path}/plugin.js</c>. Point <see cref="ScalarLikeC4OptionsExtensions.WithLikeC4" /> at the
    /// same <paramref name="path" /> so Scalar loads this script alongside its own bundle.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="path">The base path to serve the bundle from. Defaults to <see cref="ScalarLikeC4Defaults.AssetsPath" />.</param>
    /// <returns>The same <see cref="IEndpointRouteBuilder" /> for chaining.</returns>
    public static IEndpointRouteBuilder MapScalarLikeC4Assets(
        this IEndpointRouteBuilder endpoints,
        string path = ScalarLikeC4Defaults.AssetsPath)
    {
        return endpoints.MapScalarPluginBundle(
            path,
            typeof(ScalarLikeC4EndpointRouteBuilderExtensions).Assembly,
            BundleResourceName,
            "Scalar LikeC4 bundle was not embedded. Build the assets npm package (npm run build).");
    }
}
