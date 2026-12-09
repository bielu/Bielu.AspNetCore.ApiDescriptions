using Bielu.AspNetCore.AsyncApi.Scalar;
using Scalar.AspNetCore;

namespace Bielu.AspNetCore.OpenRpc.Scalar;

/// <summary>
/// Extension methods that show OpenRPC documents in a Scalar API Reference.
/// </summary>
public static class ScalarOpenRpcOptionsExtensions
{
    /// <summary>
    /// The window global the shared plugin-script helper writes documents to. The OpenRPC bundle takes its documents
    /// from Scalar's own sources and has no options, so nothing is ever written to it.
    /// </summary>
    internal const string GlobalVariableName = "__BIELU_SCALAR_OPENRPC__";

    /// <summary>
    /// Enables OpenRPC documents on this Scalar API Reference.
    /// </summary>
    /// <remarks>
    /// This adds a small script (served by <c>MapScalarOpenRpcAssets</c>) to the page via
    /// <see cref="ScalarOptions.HeadContent" />. The script registers an OpenRPC document type with Scalar's own
    /// bundle, so any source that is an OpenRPC document is shown as its methods, each with a sidebar entry. Add the
    /// documents themselves with <see cref="AddOpenRpcDocument" />.
    /// <para>
    /// Plugin document types need <c>Scalar.AspNetCore</c> 3.0.1 or later, which bundles
    /// <c>@scalar/api-reference</c> 1.80.0 (<see href="https://github.com/scalar/scalar/pull/10816">scalar/scalar#10816</see>).
    /// </para>
    /// </remarks>
    /// <param name="options">The Scalar options being configured.</param>
    /// <param name="assetsPath">The base path the OpenRPC script is served from. Defaults to <see cref="ScalarOpenRpcDefaults.AssetsPath" />.</param>
    /// <returns>The same <see cref="ScalarOptions" /> instance for chaining.</returns>
    /// <example>
    /// <code>
    /// app.MapOpenRpc();               // GET /openrpc/v1.json
    /// app.MapScalarOpenRpcAssets();
    /// app.MapScalarApiReference(options => options
    ///     .AddOpenRpcDocument("v1", "Calculator")
    ///     .WithOpenRpc());
    /// </code>
    /// </example>
    public static ScalarOptions WithOpenRpc(this ScalarOptions options, string assetsPath = ScalarOpenRpcDefaults.AssetsPath)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(assetsPath);

        return options.WithAsyncApiPluginScript(assetsPath, GlobalVariableName);
    }

    /// <summary>
    /// Adds an OpenRPC document as a source of this Scalar API Reference.
    /// </summary>
    /// <remarks>
    /// By default the source is the document <c>MapOpenRpc()</c> serves at <c>/openrpc/{documentName}.json</c>; give
    /// <paramref name="routePattern" /> for a document served anywhere else, such as a static file.
    /// </remarks>
    /// <param name="options">The Scalar options being configured.</param>
    /// <param name="documentName">The document's name; it replaces the <c>{documentName}</c> placeholder in <paramref name="routePattern" />.</param>
    /// <param name="title">The title shown in Scalar's document selector. Defaults to <paramref name="documentName" />.</param>
    /// <param name="routePattern">The route the document is served from. Defaults to <see cref="ScalarOpenRpcDefaults.DocumentRoutePattern" />.</param>
    /// <param name="isDefault">Whether this document is selected when the page opens.</param>
    /// <returns>The same <see cref="ScalarOptions" /> instance for chaining.</returns>
    /// <example>
    /// <code>
    /// app.MapScalarApiReference(options => options
    ///     .AddOpenRpcDocument("v1", "Calculator", isDefault: true)
    ///     .AddOpenRpcDocument("legacy", "Legacy", routePattern: "/rpc/{documentName}.openrpc.json")
    ///     .WithOpenRpc());
    /// </code>
    /// </example>
    public static ScalarOptions AddOpenRpcDocument(
        this ScalarOptions options,
        string documentName = ScalarOpenRpcDefaults.DocumentName,
        string? title = null,
        string routePattern = ScalarOpenRpcDefaults.DocumentRoutePattern,
        bool isDefault = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(documentName);
        ArgumentException.ThrowIfNullOrEmpty(routePattern);

        return options.AddDocument(documentName, title, routePattern, isDefault);
    }
}
