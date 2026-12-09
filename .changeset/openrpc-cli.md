---
"bielu-aspnetcore-asyncapi": minor
---

New .NET tool `Bielu.OpenRpc.Cli` (`dotnet openrpc`) with three commands:

- `validate` reports the reader's and `OpenRpcValidator`'s errors and warnings, for paths or globs, as text or JSON, failing on warnings with `--strict`.
- `diff` compares two documents the way a client sees them (removed methods, new required params, reordered or inserted params, changed schemas are breaking; additions, optional params, documented errors and deprecation are not), as text, JSON or Markdown, failing on breaking changes with `--fail-on-breaking`. Methods listed through a `$ref` are resolved within the document; one that does not resolve is reported as a warning. A document the reader reports errors for is not compared.
- `convert` converts a document between JSON and YAML. A document `validate` would report errors for is not converted; warnings do not stop it.
