---
"bielu-aspnetcore-asyncapi": patch
---

`dotnet asyncapi likec4 check` warns about each channel or operation it leaves out because its `$ref` points at another file or at nothing, and tells you to bundle the document. `--strict` makes that an error, so a model missing a relationship for such an operation no longer passes.
