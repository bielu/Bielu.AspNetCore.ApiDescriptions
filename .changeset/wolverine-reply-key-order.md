---
"bielu-aspnetcore-asyncapi": patch
---

Wolverine reply channels keep the keys they had in 3.5.0. Channel keys for tag filtering were reserved for every route and listener before any reply was added, so a listener whose address matched an earlier reply's key (`receive.quotes.get-quote.reply`) took that key and moved the reply to `….reply.2`, and an existing pointer to the reply resolved to the listener. Keys are now reserved in the order channels are added without filters, each listener followed by its reply, including replies of listeners the tags leave out.
