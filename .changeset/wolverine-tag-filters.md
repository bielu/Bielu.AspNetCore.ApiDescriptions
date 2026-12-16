---
"bielu-aspnetcore-asyncapi": minor
---

The Wolverine integration reads `[AsyncApiTags]` on message classes: every route and listener of a tagged message gets its tags, and the document's `AddIncludedTag`/`AddExcludedTag` now decide which Wolverine messages are documented, as they already did for `[AsyncApi]` members. One app can serve a document per audience, such as one with only the messages tagged for a partner.
