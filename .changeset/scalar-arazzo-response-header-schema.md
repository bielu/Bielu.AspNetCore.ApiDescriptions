---
"@bielu/scalar-arazzo": patch
"bielu-aspnetcore-asyncapi": patch
---

Arazzo for Scalar: the Data flow details show the schema of a value a step reads from a response header (`$response.header.etag`), found in the Header Object the operation's response declares. The header name is matched without regard to case, as HTTP headers are (`etag` finds `ETag`), a `$ref` to `#/components/headers/…` is followed, and a header given by `content` or (Swagger 2.0) by its own `type` is read as well. Before, every response header showed "No schema found" (#476).
