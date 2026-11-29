namespace Bielu.AspNetCore.LikeC4.Scalar;

/// <summary>
/// Shared defaults for the Scalar LikeC4 integration.
/// </summary>
public static class ScalarLikeC4Defaults
{
    /// <summary>
    /// The default base path under which the LikeC4 plugin bundle is served.
    /// </summary>
    public const string AssetsPath = "/bielu/scalar/likec4";

    /// <summary>
    /// The default name of a LikeC4 model source; it replaces the <c>{documentName}</c> placeholder in
    /// <see cref="DocumentRoutePattern" />.
    /// </summary>
    public const string DocumentName = "architecture";

    /// <summary>
    /// The default route of a LikeC4 model: the file <c>likec4 export json</c> wrote, served as a static file
    /// (<c>wwwroot/architecture.likec4.json</c> with <c>MapStaticAssets()</c> or <c>UseStaticFiles()</c>).
    /// </summary>
    public const string DocumentRoutePattern = "/{documentName}.likec4.json";
}
