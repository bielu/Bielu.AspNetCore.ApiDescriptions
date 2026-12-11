---
"bielu-aspnetcore-asyncapi": minor
---

New `[AsyncApiTags("billing", ...)]` attribute tags an `[AsyncApi]` class or one of its `[Channel]` members. The tags are added to every operation the member declares, and `AsyncApiOptions.AddIncludedTag(...)` / `AddExcludedTag(...)` (or the `IncludedTags` / `ExcludedTags` sets) keep or leave out members by them. Filters also match the `Tags` already set on `[SendOperation]` / `[ReceiveOperation]`. The source generator carries the tags too, through the new `Tags` property of `AsyncApiTypeMetadata` and `AsyncApiMemberMetadata`.

A tag name that is not a valid component key (anything beyond ASCII letters, digits, `.`, `-` and `_`, such as `quoted "tag"`) is now registered in `components.tags` under a sanitized key (`quotedtag`, then `quotedtag-2` for another name that sanitizes alike), keeping its name on the Tag Object. This also applies to the tags of `[Message]`, `[SendOperation]` and `[ReceiveOperation]`, which were registered under their raw names before.

When a filter (`AddIncludedChannel`, `AddMemberFilter`, or a tag filter) leaves out the channel or messages an operation's reply points at, the reply drops those references instead of dangling: missing reply messages are removed, and a reply left with no channel keeps only its address, or is removed.
