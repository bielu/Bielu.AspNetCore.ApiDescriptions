---
"bielu-aspnetcore-asyncapi": minor
---

New `[AsyncApiTags("billing", ...)]` attribute tags an `[AsyncApi]` class or one of its `[Channel]` members. The tags are added to every operation the member declares, and `AsyncApiOptions.AddIncludedTag(...)` / `AddExcludedTag(...)` (or the `IncludedTags` / `ExcludedTags` sets) keep or leave out members by them. Filters also match the `Tags` already set on `[SendOperation]` / `[ReceiveOperation]`. The source generator carries the tags too, through the new `Tags` property of `AsyncApiTypeMetadata` and `AsyncApiMemberMetadata`.
