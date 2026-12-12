using Bielu.AspNetCore.AsyncApi.Helpers;
using ByteBard.AsyncAPI.Models;

namespace Bielu.AspNetCore.AsyncApi.Services;

/// <summary>
/// Removes the parts of operation replies that point at channels or channel messages the document no longer has,
/// once filtering has left members out.
/// </summary>
/// <remarks>
/// A reply names its channel and messages by <c>$ref</c>, built from the attribute without checking the target, so
/// a filter that leaves out the member declaring the reply channel (or one of its messages) would otherwise leave
/// dangling references behind.
/// <list type="bullet">
/// <item>A reply message on the reply channel that the channel no longer has is removed.</item>
/// <item>
/// A reply whose channel is gone, or whose listed messages are all gone, loses its channel and messages, since its
/// contract cannot be stated any more; the reply itself is removed unless it still has an address.
/// </item>
/// </list>
/// References outside <c>#/channels/</c> (components, other documents) are left alone.
/// </remarks>
internal static class AsyncApiReplyReconciler
{
    public static void Apply(AsyncApiDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var operations = document.Operations?.Values ?? [];
        var components = document.Components?.Operations?.Values ?? [];

        foreach (var operation in operations.Concat(components))
        {
            if (operation.Reply is not { Channel.Reference.Reference: { } channelReference } reply
                || !AsyncApiLocalReference.TryGetKey(channelReference, "channels", out var channelKey))
            {
                continue;
            }

            if (document.Channels is null || !document.Channels.TryGetValue(channelKey, out var channel))
            {
                DropChannel(operation, reply);
                continue;
            }

            if (reply.Messages is not { Count: > 0 } messages)
            {
                continue;
            }

            var kept = messages.Where(message => Resolves(message, channelKey, channel)).ToList();
            if (kept.Count == 0)
            {
                DropChannel(operation, reply);
            }
            else if (kept.Count < messages.Count)
            {
                reply.Messages = kept;
            }
        }
    }

    // A message of another channel is not this method's to judge, so only a missing message of the reply channel fails.
    private static bool Resolves(AsyncApiMessageReference message, string channelKey, AsyncApiChannel channel) =>
        !AsyncApiLocalReference.TryGetChannelMessage(message.Reference?.Reference, out var messageChannel, out var messageKey)
        || messageChannel != channelKey
        || channel.Messages?.ContainsKey(messageKey) == true;

    private static void DropChannel(AsyncApiOperation operation, AsyncApiOperationReply reply)
    {
        if (reply.Address is null)
        {
            operation.Reply = null;
            return;
        }

        reply.Channel = null;
        reply.Messages = null;
    }
}
