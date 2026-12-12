using Bielu.AspNetCore.AsyncApi.Helpers;
using ByteBard.AsyncAPI.Models;
using ByteBard.AsyncAPI.Models.Interfaces;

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
/// Operations on a removed channel are removed. Replies on a removed channel are left to
/// <see cref="AsyncApiReplyReconciler"/>, which runs next.
/// </item>
/// </list>
/// References are compared as decoded JSON Pointers, so <c>#/channels/%71ueue</c> is a reference to <c>queue</c>.
/// Local references to component servers, channels and operations are judged by their targets.
/// Unused messages and schemas are left in place.
/// </remarks>
internal static class AsyncApiProtocolFilter
{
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
                if (Resolve(server, "servers", document.Components?.Servers).Protocol is { } protocol && protocols.Contains(protocol))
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
            foreach (var (key, root) in channels.ToList())
            {
                // A $ref to a component channel is judged, and cleared of removed servers, on the component itself.
                var channel = Resolve(root, "channels", document.Components?.Channels);
                if (!Keeps(channel, keptServers, protocols))
                {
                    channels.Remove(key);
                    removedChannels.Add(key);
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

        // Component channels can remain even when none of their root aliases survived.
        if (document.Components?.Channels is { } componentChannels)
        {
            foreach (var component in componentChannels.Values)
            {
                RemoveServerReferences(component, keptServers);
            }
        }

        if (removedChannels.Count == 0)
        {
            return;
        }

        var components = document.Components?.Operations;
        RemoveOperations(document.Operations, components, removedChannels);
        RemoveOperations(components, components, removedChannels);
    }

    private static void RemoveServerReferences(AsyncApiChannel channel, HashSet<string> keptServers)
    {
        if (channel.Servers is { } references)
        {
            foreach (var reference in references.Where(reference =>
                AsyncApiLocalReference.TryGetKey(reference.Reference?.Reference, "servers", out var key)
                && !keptServers.Contains(key)).ToList())
            {
                references.Remove(reference);
            }
        }
    }

    private static void RemoveOperations(
        IDictionary<string, AsyncApiOperation>? operations,
        IDictionary<string, AsyncApiOperation>? components,
        HashSet<string> removedChannels)
    {
        if (operations is null)
        {
            return;
        }

        // Resolve all aliases before removing any entries from the component dictionary.
        var removed = operations.Where(entry =>
        {
            var operation = Resolve(entry.Value, "operations", components);
            return AsyncApiLocalReference.TryGetKey(operation.Channel?.Reference?.Reference, "channels", out var channel)
                && removedChannels.Contains(channel);
        }).Select(entry => entry.Key).ToList();

        foreach (var key in removed)
        {
            operations.Remove(key);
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

    /// <summary>
    /// Follows a <c>$ref</c> to <c>#/components/{section}/…</c> to the component it names, through chains of such
    /// references. Anything else, including a reference that cannot be followed, is returned as it is.
    /// </summary>
    private static T Resolve<T>(T item, string section, IDictionary<string, T>? components)
        where T : class
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (item is IAsyncApiReferenceable { Reference.Reference: { } reference }
               && AsyncApiLocalReference.Tokens(reference) is ["components", var componentSection, var key]
               && componentSection == section
               && seen.Add(key)
               && components is not null
               && components.TryGetValue(key, out var target))
        {
            item = target;
        }

        return item;
    }

    private static string ServerKey(AsyncApiServerReference reference) =>
        AsyncApiLocalReference.TryGetKey(reference.Reference?.Reference, "servers", out var key) ? key : string.Empty;
}
