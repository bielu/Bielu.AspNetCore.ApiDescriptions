---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

When a server does not answer, the Arazzo runner names the path of the operation as it is written in the document (`/reset/{code}`), rather than with the values filled in: one of them could be a password.
