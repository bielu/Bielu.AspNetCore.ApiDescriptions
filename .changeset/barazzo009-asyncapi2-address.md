---
"bielu-aspnetcore-asyncapi": patch
---

BARAZZO009 knows the AsyncAPI version of the document a `Channel` step's source is bound to. For a document whose `AddAsyncApi` lambda sets `AsyncApiVersion = AsyncApiVersion.AsyncApi2_0`, a step naming the channel's address (`orders/{id}/shipped`) is no longer reported, and one naming the sanitized key (`ordersidshipped`), which the served 2.x document doesn't have, is reported with the address to use. When the version isn't a constant, or is set outside the document's `AddAsyncApi` lambda, either form is accepted and neither is suggested.
