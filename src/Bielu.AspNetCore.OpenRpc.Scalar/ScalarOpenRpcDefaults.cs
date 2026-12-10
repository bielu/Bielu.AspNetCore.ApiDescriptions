namespace Bielu.AspNetCore.OpenRpc.Scalar;

/// <summary>
/// Shared defaults for the Scalar OpenRPC integration.
/// </summary>
public static class ScalarOpenRpcDefaults
{
    /// <summary>
    /// The default base path under which the OpenRPC plugin bundle is served.
    /// </summary>
    public const string AssetsPath = "/bielu/scalar/openrpc";

    /// <summary>
    /// The default name of an OpenRPC document source, the one <c>AddOpenRpc()</c> registers; it replaces the
    /// <c>{documentName}</c> placeholder in <see cref="DocumentRoutePattern" />.
    /// </summary>
    public const string DocumentName = "v1";

    /// <summary>
    /// The default route of an OpenRPC document: the one <c>MapOpenRpc()</c> serves it at.
    /// </summary>
    public const string DocumentRoutePattern = "/openrpc/{documentName}.json";
}
