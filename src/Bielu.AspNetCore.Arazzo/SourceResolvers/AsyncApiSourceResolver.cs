using System.Text.Json.Nodes;
using Bielu.Arazzo;
using Bielu.Arazzo.Models;
using Bielu.AspNetCore.AsyncApi.Extensions;
using ByteBard.AsyncAPI;
using ByteBard.AsyncAPI.Models;
using ByteBard.AsyncAPI.Writers;

namespace Bielu.AspNetCore.Arazzo.SourceResolvers;

/// <summary>
/// Resolves Arazzo <c>operationId</c>/<c>channelPath</c> references against a live <see cref="AsyncApiDocument"/>.
/// Registered for <see cref="ArazzoSourceDescriptionType.AsyncApi"/> sources by <c>AddArazzo</c>'s self-wiring.
/// </summary>
public sealed class AsyncApiSourceResolver : ArazzoSourceResolver<AsyncApiDocument>
{
    /// <inheritdoc />
    public override string SourceType => ArazzoSourceDescriptionType.AsyncApi.Value;

    /// <inheritdoc />
    public override bool TryResolveOperation(AsyncApiDocument document, string operationId, out JsonNode? operation)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(operationId);

        operation = null;
        if (!document.Operations.TryGetValue(operationId, out var candidate))
        {
            return false;
        }

        operation = Serialize(candidate);
        return true;
    }

    /// <summary>AsyncAPI operations are not addressed by JSON Pointer in this package's builder; resolves an <c>/operations/{id}</c> pointer as a convenience, otherwise returns false.</summary>
    public override bool TryResolveOperationPath(AsyncApiDocument document, string jsonPointer, out JsonNode? operation)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(jsonPointer);

        operation = null;
        if (!TryParseMapPointer(jsonPointer, "/operations/", out var name))
        {
            return false;
        }

        if (!document.Operations.TryGetValue(name, out var candidate))
        {
            return false;
        }

        operation = Serialize(candidate);
        return true;
    }

    /// <summary>
    /// Resolves an <c>/channels/{name}</c> JSON Pointer, as produced by <c>ArazzoStepBuilder.Channel</c>. In an
    /// AsyncAPI 2.x document the name is the channel's address, its key in the document as written; ByteBard keys a
    /// 2.x channel by an id it makes from the address, so the address is matched too.
    /// </summary>
    public override bool TryResolveChannelPath(AsyncApiDocument document, string jsonPointer, out JsonNode? channel)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(jsonPointer);

        channel = null;
        if (!TryParseMapPointer(jsonPointer, "/channels/", out var name))
        {
            return false;
        }

        if (!document.Channels.TryGetValue(name, out var candidate) && !TryFindAsyncApi2Channel(document, name, out candidate))
        {
            return false;
        }

        channel = Serialize(candidate);
        return true;
    }

    /// <summary>
    /// The channel of an AsyncAPI 2.x <paramref name="document"/> whose address is <paramref name="address"/>. Only for
    /// 2.x: in AsyncAPI 3 a pointer names the channel's id, and a channel found by its address there would be one the
    /// pointer doesn't reach in the document as written. A channel <c>$ref</c> is skipped: it reports its target's
    /// address, but in the document as written it is keyed by its own name, so it neither answers the pointer nor
    /// makes the channel it points at ambiguous.
    /// </summary>
    private static bool TryFindAsyncApi2Channel(AsyncApiDocument document, string address, out AsyncApiChannel candidate)
    {
        candidate = null!;
        if (!document.IsAsyncApiVersion(AsyncApiVersion.AsyncApi2_0))
        {
            return false;
        }

        var matches = document.Channels.Values
            .Where(channel => channel is not AsyncApiChannelReference && channel.Address == address)
            .Take(2)
            .ToList();
        if (matches.Count != 1)
        {
            return false;
        }

        candidate = matches[0];
        return true;
    }

    private static bool TryParseMapPointer(string jsonPointer, string prefix, out string name)
    {
        name = string.Empty;
        return jsonPointer.StartsWith(prefix, StringComparison.Ordinal) &&
               JsonPointerSegment.TryUnescape(jsonPointer[prefix.Length..], out name);
    }

    private static JsonNode? Serialize(AsyncApiOperation operation) => Serialize(operation.SerializeV3);

    private static JsonNode? Serialize(AsyncApiChannel channel) => Serialize(channel.SerializeV3);

    private static JsonNode? Serialize(Action<IAsyncApiWriter> serialize)
    {
        using var stringWriter = new StringWriter();
        var writer = new AsyncApiJsonWriter(stringWriter);
        serialize(writer);
        return JsonNode.Parse(stringWriter.ToString());
    }
}
