---
"@bielu/scalar-arazzo": patch
"bielu-aspnetcore-asyncapi": patch
---

The Data flow details list a value read both whole and through a JSON Pointer (`$steps.getBank.outputs.bank` as the request body, `$steps.getBank.outputs.bank#/id` as a path parameter) once per way it is read, each with its own schema and uses, instead of one entry with the pointer's schema.
