---
"bielu-aspnetcore-asyncapi": patch
---

Arazzo startup validation resolves a `channelPath` into an AsyncAPI 2.x source only by a key the served document has: the channel's address, or a channel `$ref`'s own name. A 2.x step that names the sanitized key BARAZZO009 used to recommend (`ordersidshipped` for `[Channel("orders/{id}/shipped")]`) now fails startup, since the served document has no channel by that key; use the channel's address instead. An address that equals another channel's sanitized key now resolves to the channel at that address.
