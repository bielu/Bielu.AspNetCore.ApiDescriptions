using Bielu.AspNetCore.AsyncApi.Scalar;
using Microsoft.AspNetCore.Routing;

namespace Bielu.AspNetCore.OpenRpc.Scalar;

/// <summary>
/// Endpoint mapping for the embedded Scalar OpenRPC bundle.
/// </summary>
public static class ScalarOpenRpcEndpointRouteBuilderExtensions
{
    private const string BundleResourceName = "Bielu.AspNetCore.OpenRpc.Scalar.plugin.js";

    /// <summary>
    /// Serves the OpenRPC plugin bundle (the <c>@bielu/scalar-openrpc</c> build) at
    /// <c>{path}/plugin.js</c>. Point <see cref="ScalarOpenRpcOptionsExtensions.WithOpenRpc" /> at the
    /// same <paramref name="path" /> so Scalar loads this script alongside its own bundle.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="path">The base path to serve the bundle from. Defaults to <see cref="ScalarOpenRpcDefaults.AssetsPath" />.</param>
    /// <returns>The same <see cref="IEndpointRouteBuilder" /> for chaining.</returns>
    /// <example>
    /// <code>
    /// app.MapOpenRpc();               // GET /openrpc/v1.json
    /// app.MapScalarOpenRpcAssets();   // GET /bielu/scalar/openrpc/plugin.js
    /// app.MapScalarApiReference(options => options
    ///     .AddOpenRpcDocument("v1", "Calculator")
    ///     .WithOpenRpc());
    /// </code>
    /// </example>
    public static IEndpointRouteBuilder MapScalarOpenRpcAssets(
        this IEndpointRouteBuilder endpoints,
        string path = ScalarOpenRpcDefaults.AssetsPath)
    {
        return endpoints.MapScalarPluginBundle(
            path,
            typeof(ScalarOpenRpcEndpointRouteBuilderExtensions).Assembly,
            BundleResourceName,
            "Scalar OpenRPC bundle was not embedded. Build the assets npm package (npm run build).");
    }
}
