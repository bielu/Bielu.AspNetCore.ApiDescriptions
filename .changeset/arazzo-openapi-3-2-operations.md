---
"bielu-aspnetcore-asyncapi": patch
---

Arazzo: steps against a self-wired OpenAPI source are checked against the document as it is served, so OpenAPI 3.2 (the default on .NET 11) works.

- `ArazzoStepBuilder.OperationPath` writes a method OpenAPI has no field for, such as `COPY`, as `#/paths/{path}/additionalOperations/COPY` (OpenAPI 3.2) instead of `#/paths/{path}/copy`, which no served document contains. `QUERY` keeps its own `query` field.
- `OpenApiSourceResolver` resolves a self-wired document as the JSON `MapOpenApi()` serves at its `OpenApiVersion`, with the rules of `OpenApiJsonSourceResolver`. Startup validation now passes a reference only when it resolves in the served document: `additionalOperations` pointers resolve, a `QUERY` or `COPY` step against a document served at 3.1 (which has no place for either) fails, and an `operationId` under `webhooks` or in a callback is found.
- `OperationPath` writes a literal `%` in a path or method as `%25`, since the pointer sits in a URI fragment that resolvers percent-decode: `/files/a%20b` becomes `#/paths/~1files~1a%2520b/get`.
