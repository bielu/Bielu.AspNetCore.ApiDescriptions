using Bielu.AspNetCore.AsyncApi.Scalar;
using Scalar.AspNetCore;

namespace Bielu.AspNetCore.LikeC4.Scalar;

/// <summary>
/// Extension methods that draw LikeC4 architecture models in a Scalar API Reference.
/// </summary>
public static class ScalarLikeC4OptionsExtensions
{
    /// <summary>
    /// The window global the shared plugin-script helper writes documents to. The LikeC4 bundle takes its models
    /// from Scalar's own sources and has no options, so nothing is ever written to it.
    /// </summary>
    internal const string GlobalVariableName = "__BIELU_SCALAR_LIKEC4__";

    /// <summary>
    /// Enables LikeC4 models on this Scalar API Reference.
    /// </summary>
    /// <remarks>
    /// This adds a small script (served by <c>MapScalarLikeC4Assets</c>) to the page via
    /// <see cref="ScalarOptions.HeadContent" />. The script registers a LikeC4 document type with Scalar's own
    /// bundle, so any source that is a model written by <c>likec4 export json</c> is drawn as its views, each
    /// with a sidebar entry, as LikeC4 laid them out. Add the models themselves with <see cref="AddLikeC4Document" />.
    /// <para>
    /// Plugin document types need <c>Scalar.AspNetCore</c> 3.0.1 or later, which bundles
    /// <c>@scalar/api-reference</c> 1.80.0 (<see href="https://github.com/scalar/scalar/pull/10816">scalar/scalar#10816</see>).
    /// </para>
    /// </remarks>
    /// <param name="options">The Scalar options being configured.</param>
    /// <param name="assetsPath">The base path the LikeC4 script is served from. Defaults to <see cref="ScalarLikeC4Defaults.AssetsPath" />.</param>
    /// <returns>The same <see cref="ScalarOptions" /> instance for chaining.</returns>
    /// <example>
    /// <code>
    /// app.MapStaticAssets();          // wwwroot/architecture.likec4.json, from likec4 export json
    /// app.MapScalarLikeC4Assets();
    /// app.MapScalarApiReference(options => options
    ///     .AddDocument("v1")
    ///     .AddLikeC4Document("architecture", "Architecture")
    ///     .WithLikeC4());
    /// </code>
    /// </example>
    public static ScalarOptions WithLikeC4(this ScalarOptions options, string assetsPath = ScalarLikeC4Defaults.AssetsPath)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(assetsPath);

        return options.WithAsyncApiPluginScript(assetsPath, GlobalVariableName);
    }

    /// <summary>
    /// Adds a LikeC4 model, the JSON <c>likec4 export json</c> writes, as a source of this Scalar API Reference.
    /// </summary>
    /// <remarks>
    /// The model must be laid out, as <c>likec4 export json</c> writes it: the plugin draws the layout it holds and
    /// runs no layout engine in the browser. Serve the file yourself, for example from <c>wwwroot</c>.
    /// </remarks>
    /// <param name="options">The Scalar options being configured.</param>
    /// <param name="documentName">The model's name; it replaces the <c>{documentName}</c> placeholder in <paramref name="routePattern" />.</param>
    /// <param name="title">The title shown in Scalar's document selector. Defaults to <paramref name="documentName" />.</param>
    /// <param name="routePattern">The route the model is served from. Defaults to <see cref="ScalarLikeC4Defaults.DocumentRoutePattern" />.</param>
    /// <param name="isDefault">Whether this model is selected when the page opens.</param>
    /// <returns>The same <see cref="ScalarOptions" /> instance for chaining.</returns>
    public static ScalarOptions AddLikeC4Document(
        this ScalarOptions options,
        string documentName = ScalarLikeC4Defaults.DocumentName,
        string? title = null,
        string routePattern = ScalarLikeC4Defaults.DocumentRoutePattern,
        bool isDefault = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(documentName);
        ArgumentException.ThrowIfNullOrEmpty(routePattern);

        return options.AddDocument(documentName, title, routePattern, isDefault);
    }
}
