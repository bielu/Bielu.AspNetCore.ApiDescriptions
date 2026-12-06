using System.Text.Json.Nodes;

namespace Bielu.OpenRpc.Models;

/// <summary>Info Object: metadata about the API.</summary>
public sealed class OpenRpcInfo : IOpenRpcSerializable, IOpenRpcExtensible
{
    /// <summary>The title of the application.</summary>
    public required string Title { get; set; }

    /// <summary>A verbose description of the application. GitHub Flavored Markdown may be used.</summary>
    public string? Description { get; set; }

    /// <summary>A URL to the Terms of Service for the API.</summary>
    public string? TermsOfService { get; set; }

    /// <summary>The version of the OpenRPC document, distinct from the specification version and the API implementation's version.</summary>
    public required string Version { get; set; }

    /// <summary>Contact information for the API.</summary>
    public OpenRpcContact? Contact { get; set; }

    /// <summary>License information for the API.</summary>
    public OpenRpcLicense? License { get; set; }

    /// <inheritdoc />
    public IDictionary<string, JsonNode?>? Extensions { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode()
    {
        var obj = new JsonObject { ["title"] = Title }
            .AddOptional("description", Description)
            .AddOptional("termsOfService", TermsOfService);
        obj["version"] = Version;
        return obj.AddOptional("contact", Contact)
            .AddOptional("license", License)
            .AddExtensions(Extensions);
    }
}

/// <summary>Contact Object: contact information for the API.</summary>
public sealed class OpenRpcContact : IOpenRpcSerializable, IOpenRpcExtensible
{
    /// <summary>The identifying name of the contact person or organization.</summary>
    public string? Name { get; set; }

    /// <summary>The email address of the contact person or organization.</summary>
    public string? Email { get; set; }

    /// <summary>The URL pointing to the contact information.</summary>
    public string? Url { get; set; }

    /// <inheritdoc />
    public IDictionary<string, JsonNode?>? Extensions { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject()
        .AddOptional("name", Name)
        .AddOptional("email", Email)
        .AddOptional("url", Url)
        .AddExtensions(Extensions);
}

/// <summary>License Object: license information for the API.</summary>
public sealed class OpenRpcLicense : IOpenRpcSerializable, IOpenRpcExtensible
{
    /// <summary>The license name used for the API.</summary>
    public string? Name { get; set; }

    /// <summary>A URL to the license used for the API.</summary>
    public string? Url { get; set; }

    /// <inheritdoc />
    public IDictionary<string, JsonNode?>? Extensions { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject()
        .AddOptional("name", Name)
        .AddOptional("url", Url)
        .AddExtensions(Extensions);
}

/// <summary>External Documentation Object: a reference to external documentation.</summary>
public sealed class OpenRpcExternalDocs : IOpenRpcSerializable, IOpenRpcExtensible
{
    /// <summary>A verbose explanation of the target documentation. GitHub Flavored Markdown may be used.</summary>
    public string? Description { get; set; }

    /// <summary>The URL for the target documentation.</summary>
    public required string Url { get; set; }

    /// <inheritdoc />
    public IDictionary<string, JsonNode?>? Extensions { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode()
    {
        var obj = new JsonObject().AddOptional("description", Description);
        obj["url"] = Url;
        return obj.AddExtensions(Extensions);
    }
}

/// <summary>Tag Object: groups methods.</summary>
public sealed class OpenRpcTag : IOpenRpcSerializable, IOpenRpcExtensible
{
    /// <summary>The name of the tag.</summary>
    public required string Name { get; set; }

    /// <summary>A verbose explanation of the tag. GitHub Flavored Markdown may be used.</summary>
    public string? Description { get; set; }

    /// <summary>Additional external documentation for the tag.</summary>
    public OpenRpcExternalDocs? ExternalDocs { get; set; }

    /// <inheritdoc />
    public IDictionary<string, JsonNode?>? Extensions { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject { ["name"] = Name }
        .AddOptional("description", Description)
        .AddOptional("externalDocs", ExternalDocs)
        .AddExtensions(Extensions);
}
