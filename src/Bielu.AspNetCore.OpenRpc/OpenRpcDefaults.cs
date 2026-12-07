namespace Bielu.AspNetCore.OpenRpc;

/// <summary>Default values used by the OpenRPC integration.</summary>
public static class OpenRpcDefaults
{
    /// <summary>The name of the document <c>AddOpenRpc()</c> registers when none is given.</summary>
    public const string DefaultDocumentName = "v1";

    /// <summary>The route <c>MapOpenRpc()</c> serves documents on when none is given.</summary>
    public const string DefaultOpenRpcRoute = "/openrpc/{documentName}.json";

    /// <summary>The <c>info.version</c> of a document whose options set no <c>Info</c>.</summary>
    public const string DefaultInfoVersion = "1.0.0";
}
