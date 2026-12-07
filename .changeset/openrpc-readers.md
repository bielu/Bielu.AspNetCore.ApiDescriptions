---
"bielu-aspnetcore-asyncapi": minor
---

New package `Bielu.OpenRpc.NET.Readers`: reads OpenRPC documents from JSON or YAML (`OpenRpcStringReader`, `OpenRpcTextReader`, `OpenRpcStreamReader`) into `Bielu.OpenRpc.NET` models. Malformed input produces diagnostics with JSON Pointer paths instead of exceptions, and missing required fields get defaults so the partial document can still be inspected. Unknown fields on objects that allow extensions are kept as extensions, so read-then-write round-trips; Error, Server Variable, Example Pairing, Components and Reference objects drop their unknown fields, `x-` fields included, with a warning. `OpenRpcReaderSettings.IgnoreUnrecognizedFields = false` also warns about each unknown field on an extensible object without an `x-` prefix.
