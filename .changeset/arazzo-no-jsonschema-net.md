---
"bielu-aspnetcore-asyncapi": patch
---

`Bielu.Arazzo.NET` no longer depends on `JsonSchema.Net`. Workflow inputs are still checked to be a well-formed JSON Schema, and the error now says where the problem is. Validating a document twice no longer fails on inputs with an `$id`, and inputs can have keywords JSON Schema doesn't define, such as `x-` extensions.
