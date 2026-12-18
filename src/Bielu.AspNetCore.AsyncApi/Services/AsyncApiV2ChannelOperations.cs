// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using ByteBard.AsyncAPI.Models;

namespace Bielu.AspNetCore.AsyncApi.Services;

/// <summary>
/// Prepares a 3.x model for ByteBard's 2.x writer, which writes one <c>subscribe</c> (send) and one <c>publish</c>
/// (receive) operation per channel: the first of the document's operations on that channel with that action. A
/// generator that documents one operation per message, such as one per Wolverine route, would lose every message
/// but the first operation's.
/// </summary>
/// <remarks>
/// <see cref="ForV2"/> returns a copy of the document whose first operation of each channel and action carries
/// every message of that channel's operations with that action, so the writer writes them as <c>message.oneOf</c>.
/// The copy shares everything else with the document, which isn't changed. The merged operation keeps the first
/// operation's fields (bindings, security, tags, traits), but its summary and description only when every merged
/// operation has the same ones: one message's summary would describe them all. Operations are matched to a channel
/// by the channel reference they hold, and references to operations are left as they are.
/// </remarks>
internal static class AsyncApiV2ChannelOperations
{
    /// <summary>
    /// The document to give ByteBard's 2.x writer: <paramref name="document"/> itself when no channel has more than
    /// one operation with the same action, otherwise a copy with those operations merged.
    /// </summary>
    public static AsyncApiDocument ForV2(AsyncApiDocument document)
    {
        var groups = document.Operations
            .Where(operation => IsMergeable(operation.Value))
            .GroupBy(operation => (operation.Value.Action, Channel: operation.Value.Channel.Reference.Reference))
            .Where(group => group.Count() > 1)
            .ToList();
        if (groups.Count == 0)
        {
            return document;
        }

        var merged = groups.ToDictionary(group => group.First().Key, group => Merge(group.Select(operation => operation.Value).ToList()));
        var operations = new Dictionary<string, AsyncApiOperation>(StringComparer.Ordinal);
        foreach (var (key, operation) in document.Operations)
        {
            operations[key] = merged.TryGetValue(key, out var mergedOperation) ? mergedOperation : operation;
        }

        return new AsyncApiDocument
        {
            Asyncapi = document.Asyncapi,
            Id = document.Id,
            Info = document.Info,
            Servers = document.Servers,
            DefaultContentType = document.DefaultContentType,
            Channels = document.Channels,
            Operations = operations,
            Components = document.Components,
            Extensions = document.Extensions,
        };
    }

    private static bool IsMergeable(AsyncApiOperation operation) =>
        operation is not AsyncApiOperationReference && !string.IsNullOrEmpty(operation.Channel?.Reference?.Reference);

    private static AsyncApiOperation Merge(IReadOnlyList<AsyncApiOperation> operations)
    {
        var first = operations[0];
        return new AsyncApiOperation
        {
            Action = first.Action,
            Channel = first.Channel,
            Title = Shared(operations, operation => operation.Title),
            Summary = Shared(operations, operation => operation.Summary),
            Description = Shared(operations, operation => operation.Description),
            Security = first.Security,
            Tags = first.Tags,
            ExternalDocs = first.ExternalDocs,
            Bindings = first.Bindings,
            Traits = first.Traits,
            Reply = first.Reply,
            Extensions = first.Extensions,
            Messages = Messages(operations),
        };
    }

    /// <summary>
    /// Every operation's messages, each once. An operation without messages carries all of its channel's, and so
    /// does the merged one: the writer then writes the channel's messages.
    /// </summary>
    private static List<AsyncApiMessageReference> Messages(IReadOnlyList<AsyncApiOperation> operations)
    {
        if (operations.Any(operation => operation.Messages is not { Count: > 0 }))
        {
            return [];
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        return operations
            .SelectMany(operation => operation.Messages)
            .Where(message => message.Reference?.Reference is not { } reference || seen.Add(reference))
            .ToList();
    }

    private static string? Shared(IReadOnlyList<AsyncApiOperation> operations, Func<AsyncApiOperation, string?> value)
    {
        var first = value(operations[0]);
        return operations.All(operation => string.Equals(value(operation), first, StringComparison.Ordinal)) ? first : null;
    }
}
