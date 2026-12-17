using System.Diagnostics.CodeAnalysis;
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
    /// AsyncAPI 2.x document the name is a key of the document as written (a channel's address, or a channel
    /// <c>$ref</c>'s own name), not the id ByteBard's model keys the channel by; in AsyncAPI 3 it is the channel's id.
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

        AsyncApiChannel? candidate;
        if (document.IsAsyncApiVersion(AsyncApiVersion.AsyncApi2_0))
        {
            if (!TryFindWrittenAsyncApi2Channel(document, name, out candidate))
            {
                return false;
            }
        }
        else if (!document.Channels.TryGetValue(name, out candidate))
        {
            return false;
        }

        channel = Serialize(candidate);
        return true;
    }

    /// <summary>
    /// The channel an AsyncAPI 2.x <paramref name="document"/> writes under <paramref name="key"/>. A 2.x pointer names
    /// a key of the document as served, never ByteBard's model id, so this mirrors the key ByteBard writes each channel
    /// under (see <see cref="GetWrittenAsyncApi2Key"/>). A key that two channels are written under is ambiguous and
    /// resolves to nothing; such a document can't be served anyway.
    /// </summary>
    private static bool TryFindWrittenAsyncApi2Channel(AsyncApiDocument document, string key, [NotNullWhen(true)] out AsyncApiChannel? candidate)
    {
        candidate = null;
        foreach (var (modelKey, channel) in document.Channels)
        {
            if (channel is null || GetWrittenAsyncApi2Key(document, modelKey, channel) != key)
            {
                continue;
            }

            if (candidate is not null)
            {
                candidate = null;
                return false;
            }

            candidate = channel;
        }

        return candidate is not null;
    }

    /// <summary>
    /// The key ByteBard writes a 2.x channel under: a channel <c>$ref</c> to another root channel keeps its model key
    /// (its own name in the document), any other channel is written under its address, or under its model key when it
    /// has none.
    /// </summary>
    private static string GetWrittenAsyncApi2Key(AsyncApiDocument document, string modelKey, AsyncApiChannel channel)
    {
        if (channel is AsyncApiChannelReference reference && TryGetLocalPointer(reference.Reference, out var tokens) && tokens is ["channels", _])
        {
            return modelKey;
        }

        var address = GetAddress(document, channel);
        return string.IsNullOrWhiteSpace(address) ? modelKey : address;
    }

    /// <summary>
    /// The address of <paramref name="channel"/>. A <c>$ref</c> reports its target's address only once something has
    /// written the document (writing binds it to its target), so a local <c>$ref</c> into <c>components/channels</c> is
    /// followed here instead; the depth limit stops a reference cycle.
    /// </summary>
    private static string? GetAddress(AsyncApiDocument document, AsyncApiChannel channel, int depth = 0)
    {
        var address = channel.Address;
        if (address is not null
            || depth > 8
            || channel is not AsyncApiChannelReference reference
            || !TryGetLocalPointer(reference.Reference, out var tokens)
            || tokens is not ["components", "channels", var name]
            || document.Components?.Channels is not { } components
            || !components.TryGetValue(name, out var target)
            || target is null)
        {
            return address;
        }

        return GetAddress(document, target, depth + 1);
    }

    private static bool TryGetLocalPointer(AsyncApiReference reference, out string[] tokens)
    {
        tokens = [];
        if (reference.IsExternal || !JsonPointer.TryFromUriFragment(reference.FragmentId, out var pointer))
        {
            return false;
        }

        tokens = pointer.Tokens;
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
