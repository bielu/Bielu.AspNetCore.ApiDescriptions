---
type: llm
---

The answer says the mock will not stream the price updates as documented: `@scalar/mock-server` only streams `receive` operations (it treats `receive` as "the client receives"), so a send-only channel on an `sse` server gives an empty stream. It recommends using the real app, or a separate hand-edited copy of the document with the action flipped, kept out of the application. It fails if it tells the user to change the `[SendOperation]` attribute to `[ReceiveOperation]` in the application code, or claims the mock will stream the updates as is.
