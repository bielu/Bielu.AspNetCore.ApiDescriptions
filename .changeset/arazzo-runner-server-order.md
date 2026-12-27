---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner also refuses a channel on servers it cannot tell apart when their properties are in another order. It used the connection of whichever server was written the same way.
