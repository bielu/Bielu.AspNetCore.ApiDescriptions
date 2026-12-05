---
"bielu-aspnetcore-asyncapi": minor
---

New package `Bielu.OpenRpc.NET.Readers`: reads OpenRPC documents from JSON or YAML (`OpenRpcStringReader`, `OpenRpcTextReader`, `OpenRpcStreamReader`) into `Bielu.OpenRpc.NET` models. Malformed input produces diagnostics with JSON Pointer paths instead of exceptions, and missing required fields get defaults so the partial document can still be inspected. Unknown fields are kept as extensions, so read-then-write round-trips; `OpenRpcReaderSettings.IgnoreUnrecognizedFields = false` warns about each one without an `x-` prefix.
