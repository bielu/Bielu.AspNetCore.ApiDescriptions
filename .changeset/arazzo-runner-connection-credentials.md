---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner sends the broker bridge the credentials of the server whose connection it uses. For a channel on several servers it could send those of another one. When the servers have different credentials, a bridge that needs some to list its connections gets those selected in the Authentication section, and a run asks for those of every server, unless one of them needs none.
