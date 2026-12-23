---
type: llm
---

The code marks the hub method `SendMessage` (which clients invoke, so the application receives the message) with `[ReceiveOperation]`, and marks `IChatClient.ReceiveMessage` (which the application pushes to clients) with `[SendOperation]`. It fails if `SendMessage` is a `[SendOperation]`, if `ReceiveMessage` is a `[ReceiveOperation]`, or if it uses the removed `[PublishOperation]`/`[SubscribeOperation]` attributes.
