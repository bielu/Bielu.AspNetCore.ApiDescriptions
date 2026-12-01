---
"bielu-aspnetcore-asyncapi": minor
---

New package `Bielu.AspNetCore.OpenRpc`: generates OpenRPC documents for JSON-RPC servers in ASP.NET Core apps.

- `AddOpenRpc(options => options.AddMethods<Calculator>())` describes the public instance methods of a JSON-RPC target class. Parameters become params, the return type (tasks unwrapped) the result, and object types become `components/schemas` entries.
- Methods are described further with `[OpenRpcMethod]` (name, notification) and `[OpenRpcError]`, plus ASP.NET Core's `[EndpointSummary]`, `[EndpointDescription]`, `[Tags]`, `[ExcludeFromDescription]` and `[Obsolete]`.
- `MapOpenRpc()` serves the documents (JSON, or YAML for a `.yaml` route) with ETags. The documents are also written at build time by `dotnet getdocument`, listed by the API catalog and MCP server, and returned for `rpc.discover` by `GetOpenRpcDiscoveryDocumentAsync()`.
- Documents are validated when built. Document transformers, serialized-document transformers and custom `IOpenRpcMethodProvider`s extend them.
