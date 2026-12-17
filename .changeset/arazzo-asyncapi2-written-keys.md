---
"bielu-aspnetcore-asyncapi": patch
---

Arazzo startup validation resolves a `channelPath` into an AsyncAPI 2.x source only by a key the served document has: a channel's address, or a channel `$ref`'s own name. ByteBard's internal channel id (`ordersidshipped` for `orders/{id}/shipped`) no longer resolves, since the served document has no channel by that key, and an address that equals another channel's id now resolves to the channel at that address instead of the other one.
