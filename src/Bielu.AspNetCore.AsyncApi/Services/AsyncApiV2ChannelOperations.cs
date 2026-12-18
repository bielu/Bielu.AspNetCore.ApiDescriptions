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
/// <para>
/// <see cref="ForV2"/> returns a copy of the document in which the first operation of each channel and action
/// carries every message of that channel's operations with that action and the same security, so the writer writes
/// them as <c>message.oneOf</c>. The copy shares everything else with the document, which isn't changed.
/// </para>
/// <para>
/// A 2.x operation has one security list for all its messages, so an operation requiring other schemes than the
/// first one's isn't merged into it: its messages would otherwise be advertised under a requirement that isn't
/// theirs. As 2.x can't hold a second operation with the same action on a channel, the writer leaves those messages
/// out, as it did before.
/// </para>
/// <para>
/// References to operations (<c>#/operations/...</c>, <c>#/components/operations/...</c>) are resolved against
/// the document and take part like the operations they point to; the merged operation takes the place of the
/// first of them, reference or not, so the writer picks it. A reference that doesn't resolve is left as it is.
/// </para>
/// <para>
/// The merged operation keeps the first operation's fields (bindings, security, tags, traits), but its title,
/// summary and description only when every merged operation has the same ones: one message's summary would
/// describe them all. Operations are matched to a channel by the channel reference they hold.
/// </para>
/// </remarks>
internal static class AsyncApiV2ChannelOperations
{
    private const string OperationsPointer = "#/operations/";
    private const string ComponentOperationsPointer = "#/components/operations/";

    /// <summary>
    /// The document to give ByteBard's 2.x writer: <paramref name="document"/> itself when no channel has more than
    /// one operation with the same action and security, otherwise a copy with those operations merged.
    /// </summary>
    public static AsyncApiDocument ForV2(AsyncApiDocument document)
    {
        var resolved = document.Operations
            .Select(operation => (operation.Key, Operation: Resolve(document, operation.Value)))
            .Where(operation => operation.Operation is not null && !string.IsNullOrEmpty(operation.Operation.Channel?.Reference?.Reference))
            .Select(operation => (operation.Key, Operation: operation.Operation!))
            .ToList();

        // Per channel and action, the first operation (in document order) and those requiring what it does.
        var merged = new Dictionary<string, AsyncApiOperation>(StringComparer.Ordinal);
        foreach (var group in resolved.GroupBy(operation => (operation.Operation.Action, Channel: operation.Operation.Channel.Reference.Reference)))
        {
            var first = group.First();
            var security = SecurityKey(first.Operation);
            var compatible = group
                .Where(operation => SecurityKey(operation.Operation) == security)
                .Select(operation => operation.Operation)
                .ToList();
            if (compatible.Count > 1)
            {
                merged[first.Key] = Merge(compatible);
            }
        }

        if (merged.Count == 0)
        {
            return document;
        }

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

    /// <summary>
    /// The operation <paramref name="operation"/> is, following references within the document; null for a
    /// reference that doesn't resolve (or loops).
    /// </summary>
    private static AsyncApiOperation? Resolve(AsyncApiDocument document, AsyncApiOperation operation)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (operation is AsyncApiOperationReference reference)
        {
            var pointer = reference.Reference?.Reference;
            if (pointer is null || !visited.Add(pointer) || Target(document, pointer) is not { } target)
            {
                return null;
            }

            operation = target;
        }

        return operation;
    }

    private static AsyncApiOperation? Target(AsyncApiDocument document, string pointer)
    {
        var (operations, key) = pointer.StartsWith(ComponentOperationsPointer, StringComparison.Ordinal)
            ? (document.Components?.Operations, pointer[ComponentOperationsPointer.Length..])
            : pointer.StartsWith(OperationsPointer, StringComparison.Ordinal)
                ? (document.Operations, pointer[OperationsPointer.Length..])
                : (null, "");
        return operations is not null && operations.TryGetValue(Unescape(key), out var target) ? target : null;
    }

    // JSON pointer escapes (RFC 6901): ~1 is "/", ~0 is "~".
    private static string Unescape(string token) => token.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);

    /// <summary>
    /// The schemes an operation requires, in a form two operations can be compared by: each referenced scheme's
    /// pointer, or an inline scheme's type, name and location, in order.
    /// </summary>
    private static string SecurityKey(AsyncApiOperation operation) =>
        string.Join(
            "|",
            (operation.Security ?? [])
                .Select(scheme => scheme is AsyncApiSecuritySchemeReference { Reference.Reference: { } pointer }
                    ? pointer
                    : $"inline:{scheme.Type}:{scheme.Name}:{scheme.In}:{scheme.Scheme}")
                .Order(StringComparer.Ordinal));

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
