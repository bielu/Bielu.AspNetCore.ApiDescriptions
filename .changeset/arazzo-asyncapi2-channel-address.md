---
"bielu-aspnetcore-asyncapi": patch
---

Arazzo startup validation resolves a `channelPath` into an AsyncAPI 2.x source by the channel's address, its key in the document as written. ByteBard keys a 2.x channel by an id made from the address (`orders.created` becomes `orderscreated`), so a step pointing at a 2.x document's channel failed validation with the key that resolves in the served document. AsyncAPI 3 channels still resolve by id only.
