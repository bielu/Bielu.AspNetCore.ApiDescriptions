---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner sends the broker bridge only the credentials the channel's own servers ask for. It sent the first that were entered for any server of the AsyncAPI document, which could be the token of a SignalR hub. For a hub that takes a user and password or a token, it now uses or asks for the token, as only that can be sent.
