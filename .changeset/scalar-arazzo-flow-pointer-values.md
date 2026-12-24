---
"@bielu/scalar-arazzo": patch
"bielu-aspnetcore-asyncapi": patch
---

The Data flow details list a value read both whole and through a JSON Pointer (`$steps.getBank.outputs.bank` as the request body, `$steps.getBank.outputs.bank#/id` as a path parameter) once per way it is read, each with its own schema and uses, instead of one entry with the pointer's schema. The Data flow arrows name the pointer a value is read through as well (`banks#/count`, `bank#/id, etag`), so an arrow no longer reads as carrying the whole object when only one property flows.
