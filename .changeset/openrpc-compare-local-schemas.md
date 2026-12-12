---
"bielu-aspnetcore-asyncapi": patch
---

OpenRPC diff follows local JSON Pointer references inside schemas, including recursive schemas. A type change behind an unchanged reference can now fail `--fail-on-breaking`. Unresolved schema references report an incomplete comparison. Literal example values containing a `$ref` no longer trigger that diagnostic.
