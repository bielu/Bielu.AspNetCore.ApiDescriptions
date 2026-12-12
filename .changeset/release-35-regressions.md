---
"bielu-aspnetcore-asyncapi": patch
"@bielu/scalar-openrpc": patch
---

Preserve exact numbers typed into the Scalar OpenRPC console, and send methods without a result as notifications. Keep nullable collection items and dictionary values in OpenRPC schemas for DTOs. Ignore reordered JSON Schema `required` entries in OpenRPC diff. Remove dangling operation and server references when filtering AsyncAPI documents by protocol.
