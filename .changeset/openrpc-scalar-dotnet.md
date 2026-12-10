---
"bielu-aspnetcore-asyncapi": minor
---

Add `Bielu.AspNetCore.OpenRpc.Scalar`, which shows OpenRPC documents in the Scalar API Reference with the `@bielu/scalar-openrpc` plugin. `MapScalarOpenRpcAssets()` serves the embedded bundle, `WithOpenRpc()` loads it on the page, and `AddOpenRpcDocument("v1", "Calculator")` adds the document `MapOpenRpc()` serves (`/openrpc/{documentName}.json` by default).
