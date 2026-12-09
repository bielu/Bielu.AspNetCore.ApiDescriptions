---
"bielu-aspnetcore-asyncapi": patch
---

The `validate` and `lint` commands of `dotnet asyncapi`, `dotnet arazzo`, `dotnet overlay` and `dotnet openrpc` no longer stop when a `--file` glob points into a directory that does not exist. That pattern is reported as not found, and the other files are still checked.
