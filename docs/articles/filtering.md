# Filtering a Document

Several options decide which declared channels go into an AsyncAPI document. They can be combined: a
channel is in the document only when every one of them keeps it.

| Option | Keeps |
|--------|-------|
| `[AsyncApi("name")]` | Classes declared for this document, see [Multiple Documents](multiple-documents.md) |
| `AddIncludedChannel("orders")` | Only the listed channels, when any are listed |
| `AddMemberFilter((type, member) => ...)` | Members your own predicate accepts |
| `AddAsyncApiForApiVersions(...)` | Members of the document's API version, see [Multiple Documents](multiple-documents.md#5-one-document-per-api-version) |

## Member filters

`AddMemberFilter` takes a predicate over the declaring type and one of its members: a `[Channel]`
method or property, or the class itself for a class-level `[Channel]`. Return `false` to leave the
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
