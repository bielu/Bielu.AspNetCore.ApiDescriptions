---
"bielu-aspnetcore-asyncapi": minor
---

Add `Bielu.AspNetCore.OpenRpc.Scalar.Aspire`, which shows OpenRPC documents in a Scalar.Aspire API Reference resource. `WithOpenRpc()` loads the `@bielu/scalar-openrpc` plugin module from jsDelivr, pinned to the npm version released with it (`pluginUrl:` loads it from elsewhere), and `AddOpenRpcDocument("v1", "Calculator")` adds the document `MapOpenRpc()` serves (`/openrpc/{documentName}.json` by default) as a source of an API reference.
