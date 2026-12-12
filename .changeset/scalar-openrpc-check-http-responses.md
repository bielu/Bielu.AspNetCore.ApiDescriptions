---
"@bielu/scalar-openrpc": patch
"bielu-aspnetcore-asyncapi": patch
---

The Scalar OpenRPC console checks the JSON-RPC version and response ID for HTTP calls. An unrelated or malformed response appears as a failure. Protocol errors with a null ID remain visible, and an empty successful response still confirms a notification was sent.
