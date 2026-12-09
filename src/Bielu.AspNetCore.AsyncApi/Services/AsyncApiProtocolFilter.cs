using ByteBard.AsyncAPI.Models;

namespace Bielu.AspNetCore.AsyncApi.Services;

/// <summary>
/// Narrows a finished document to the servers and channels of a set of protocols: <see cref="AsyncApiOptions.IncludedProtocols"/>.
/// </summary>
/// <remarks>
/// It runs after the document transformers, so channels that integrations such as Wolverine add are filtered too.
/// <list type="bullet">
/// <item>Servers of other protocols are removed.</item>
/// <item>
/// A channel is kept when it lists a kept server, or, listing no server, when it has a binding of an included
/// protocol (the binding key, or the same key with an <c>x-</c> prefix). A channel that lists no server and has
/// no such binding is removed, although AsyncAPI reads it as available on every server.
/// </item>
/// <item>Kept channels lose their references to removed servers.</item>
/// <item>
/// Operations on a removed channel are removed. A reply on a removed channel loses its channel and messages, and is
/// removed when it has no address left.
/// </item>
/// </list>
/// Components (messages, schemas) the removed channels and operations used are left in place.
/// </remarks>
internal static class AsyncApiProtocolFilter
{
    private const string ServerPrefix = "#/servers/";
    private const string ChannelPrefix = "#/channels/";

    public static void Apply(AsyncApiDocument document, ISet<string> protocols)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(protocols);
        if (protocols.Count == 0)
        {
            return;
        }

        var keptServers = new HashSet<string>(StringComparer.Ordinal);
        if (document.Servers is { } servers)
        {
            foreach (var (key, server) in servers.ToList())
            {
                if (server.Protocol is { } protocol && protocols.Contains(protocol))
                {
                    keptServers.Add(key);
                }
                else
                {
                    servers.Remove(key);
                }
            }
        }

        var removedChannels = new HashSet<string>(StringComparer.Ordinal);
        if (document.Channels is { } channels)
        {
            foreach (var (key, channel) in channels.ToList())
            {
                if (!Keeps(channel, keptServers, protocols))
                {
                    channels.Remove(key);
                    removedChannels.Add(ChannelPrefix + key);
                    continue;
                }

                if (channel.Servers is { } references)
                {
                    foreach (var reference in references.Where(reference => !keptServers.Contains(ServerKey(reference))).ToList())
                    {
                        references.Remove(reference);
                    }
                }
            }
        }

        if (removedChannels.Count > 0 && document.Operations is { } operations)
        {
            foreach (var (key, operation) in operations.ToList())
            {
                if (operation.Channel?.Reference?.Reference is { } channel && removedChannels.Contains(channel))
                {
                    operations.Remove(key);
                }
                else if (operation.Reply is { Channel.Reference.Reference: { } replyChannel } reply && removedChannels.Contains(replyChannel))
                {
                    // The reply's messages are messages of its channel, so they go with it. A reply address
                    // still says where the reply goes; without one, nothing of the reply is left.
                    if (reply.Address is null)
                    {
                        operation.Reply = null;
                    }
                    else
                    {
                        reply.Channel = null;
                        reply.Messages = null;
                    }
                }
            }
        }
    }

    private static bool Keeps(AsyncApiChannel channel, HashSet<string> keptServers, ISet<string> protocols)
    {
        if (channel.Servers is { Count: > 0 } references)
        {
            return references.Any(reference => keptServers.Contains(ServerKey(reference)));
        }

        return channel.Bindings is { } bindings
               && bindings.Keys.Any(key => protocols.Contains(key)
                                           || (key.StartsWith("x-", StringComparison.Ordinal) && protocols.Contains(key[2..])));
    }

    private static string ServerKey(AsyncApiServerReference reference) =>
        reference.Reference?.Reference is { } value && value.StartsWith(ServerPrefix, StringComparison.Ordinal)
            ? value[ServerPrefix.Length..]
            : string.Empty;
}
