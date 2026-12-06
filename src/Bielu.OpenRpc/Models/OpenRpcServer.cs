using System.Text.Json.Nodes;

namespace Bielu.OpenRpc.Models;

/// <summary>Server Object: a server the API, or one of its methods or links, is available on.</summary>
public sealed class OpenRpcServer : IOpenRpcSerializable, IOpenRpcExtensible
{
    /// <summary>
    /// The URL of the server. It may be relative to where the document is served, and may contain variables
    /// in braces, such as <c>{port}</c>, taken from <see cref="Variables"/>.
    /// </summary>
    public required string Url { get; set; }

    /// <summary>The name of the server.</summary>
    public string? Name { get; set; }

    /// <summary>A short summary of the server.</summary>
    public string? Summary { get; set; }

    /// <summary>A verbose description of the server. GitHub Flavored Markdown may be used.</summary>
    public string? Description { get; set; }

    /// <summary>The variables substituted into <see cref="Url"/>, by name.</summary>
    public IDictionary<string, OpenRpcServerVariable>? Variables { get; set; }

    /// <inheritdoc />
    public IDictionary<string, JsonNode?>? Extensions { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject { ["url"] = Url }
        .AddOptional("name", Name)
        .AddOptional("summary", Summary)
        .AddOptional("description", Description)
        .AddMap("variables", Variables)
        .AddExtensions(Extensions);
}

/// <summary>Server Variable Object: a variable substituted into a server's URL.</summary>
public sealed class OpenRpcServerVariable : IOpenRpcSerializable
{
    /// <summary>The value used when no other value is supplied.</summary>
    public required string Default { get; set; }

    /// <summary>The values the variable is limited to, if any.</summary>
    public IList<string>? Enum { get; set; }

    /// <summary>A description of the variable. GitHub Flavored Markdown may be used.</summary>
    public string? Description { get; set; }

    /// <inheritdoc />
    public JsonNode ToJsonNode() => new JsonObject { ["default"] = Default }
        .AddStrings("enum", Enum)
        .AddOptional("description", Description);
}
