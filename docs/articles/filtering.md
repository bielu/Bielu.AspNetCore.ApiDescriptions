# Filtering a Document

Several options decide which channels go into an AsyncAPI document. They can be combined: a channel
is in the document only when every one of them keeps it.

| Option | Keeps |
|--------|-------|
| `[AsyncApi("name")]` | Classes declared for this document, see [Multiple Documents](multiple-documents.md) |
| `AddIncludedChannel("orders")` | Only the listed channels, when any are listed |
| `AddIncludedTag("billing")` / `AddExcludedTag("internal")` | Members with (or without) a tag, see [Tags](#tags) |
| `AddIncludedProtocol("kafka")` | Servers of the listed protocols and the channels on them, see [Protocols](#protocols) |
| `AddMemberFilter((type, member) => ...)` | Members your own predicate accepts |
| `AddAsyncApiForApiVersions(...)` | Members of the document's API version, see [Multiple Documents](multiple-documents.md#5-one-document-per-api-version) |

## Member filters

`AddMemberFilter` takes a predicate over the declaring type and one of its members: a `[Channel]`
method, or the class itself for a class-level `[Channel]`. Return `false` to leave the
member out.

```csharp
builder.Services.AddAsyncApi("public", options => options
    .AddMemberFilter((type, member) => type.Type.Namespace?.EndsWith(".Internal") != true));
```

- A member is used only when every filter accepts it, including the ones integrations such as API
  versioning add.
- Filters run on the metadata provider's output, before any channel, message, schema or operation is
  built. A rejected member contributes nothing: its channel, messages and operations are all left out.
  This works with the source-generated metadata provider as well as the reflection-based one.
- Channels that document transformers add, such as [Wolverine](wolverine.md)'s, are not members and
  are not filtered. Remove them in a document transformer, or with an [overlay](overlay/overview.md).
  Tags are the exception: Wolverine applies the tag filters below to its message classes.

## Replies to channels left out

An operation's reply names its channel and messages by reference. When a filter leaves out the member
that declares the reply channel, or one of the reply's messages, the reply would point at nothing, so
once the document transformers have run:

- A reply message that its channel no longer has is removed from the reply.
- A reply whose channel is gone, or whose listed messages are all gone, loses its channel and messages,
  and is removed unless it still has an address (`ReplyAddressLocation`).

Documents built without any filter are left as they are.

## Tags

`[AsyncApiTags]` tags an `[AsyncApi]` class, one of its `[Channel]` methods, or a [Wolverine](wolverine.md#tags-and-filtering) message class. Tags on a
class apply to all its members. The attribute can be repeated.

```csharp
[AsyncApi]
[AsyncApiTags("billing")]
public class InvoiceEvents
{
    [Channel("invoices/issued")]
    [SendOperation(typeof(InvoiceIssued))]
    public void Issued() { }

    [Channel("invoices/audited")]
    [AsyncApiTags("internal")]
    [SendOperation(typeof(InvoiceAudited))]
    public void Audited() { }
}
```

The tags are written to the document: every operation the member declares gets them, after the tags of
its own `[SendOperation]`/`[ReceiveOperation]`, and each tag is listed under `components.tags`.

They also decide which members a document uses:

```csharp
builder.Services.AddAsyncApi("billing", options => options.AddIncludedTag("billing"));
builder.Services.AddAsyncApi("public", options => options.AddExcludedTag("internal"));
```

- A member's tags are those of its `[AsyncApiTags]`, of its class's `[AsyncApiTags]`, and the `Tags` of
  its operations, so code that already tags its operations can be filtered without the new attribute.
- With included tags, a member is kept when it has at least one of them. A member with an excluded tag
  is left out, even when it also has an included one. Tags are compared case-insensitively.
- Filtering applies to whole members: a member that is left out contributes none of its channel,
  messages and operations, even when only one of its operations carries the tag.
- `IncludedTags` and `ExcludedTags` can also be edited directly as sets.
- [Wolverine](wolverine.md#tags-and-filtering) applies the same rules to the `[AsyncApiTags]` of its message
  classes: a message they leave out gets none of its routes or listeners documented. Channels that other
  document transformers add are not filtered.

## Protocols

`AddIncludedProtocol` narrows a document to one or more protocols, such as `kafka` or `sqs`:

```csharp
builder.Services.AddAsyncApi("kafka", options => options
    .AddServer("broker", "localhost:9092", "kafka")
    .AddServer("queues", "sqs.eu-west-1.amazonaws.com", "sqs")
    .AddIncludedProtocol("kafka"));
```

- Servers of other protocols are removed from the document.
- A channel is kept when it lists one of the kept servers (`[Channel("orders", Servers = ["broker"])]`).
  A channel that lists no server is kept only when it has a binding of one of the protocols, for
  example a `kafka` channel binding registered with `AddChannelBinding`. Otherwise it is removed, even
  though AsyncAPI reads a channel without servers as available on every server.
- Kept channels lose their references to removed servers. Operations on removed channels are removed,
  and replies on them are handled as described in [Replies to channels left out](#replies-to-channels-left-out).
  Messages and schemas they used stay in `components`.
- A channel or server written as a `$ref` to `#/components/channels/…` or `#/components/servers/…` is
  judged by the component it names, and a kept one stays a `$ref`. References are compared as JSON
  Pointers, so `#/channels/%71ueue` and `#/channels/queue` name the same channel.
- The filter runs after the document transformers, so it covers every channel, including those that
  integrations such as [Wolverine](wolverine.md) add, not only `[Channel]` members.
- Protocols are compared case-insensitively. `IncludedProtocols` can also be edited directly as a set.
