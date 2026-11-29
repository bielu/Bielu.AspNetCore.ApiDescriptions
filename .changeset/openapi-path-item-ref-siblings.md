---
"bielu-aspnetcore-asyncapi": patch
---

An OpenAPI Path Item with a local `$ref` keeps the operations defined beside it: `OpenApiJsonSourceResolver` (and so `dotnet arazzo validate --source` and `impact`) resolves both the referenced and the adjacent operations, instead of only the ones the `$ref` target holds.
