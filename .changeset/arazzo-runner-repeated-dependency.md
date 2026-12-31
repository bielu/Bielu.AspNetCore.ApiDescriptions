---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner no longer runs a workflow twice that others depend on, when it had already run by a `goto` and went on to another workflow itself. Its calls were repeated, although they had succeeded.
