---
"@bielu/scalar-openrpc": minor
---

Show each OpenRPC method in full: summary, description, a deprecated badge, tags, its `paramStructure` and what it means for a call, its params in order with required flags and schemas, its result (or that it is a notification), its errors with their code, message and data, the servers it overrides the document's with, its links and its `x-*` extensions. Each example pairing shows its params and result side by side, with the JSON-RPC request body they make (an object for `by-name`, an array for `by-position`) and a copy button. Schemas show their type, format, allowed values, bounds, nested properties (folding), array items and `oneOf`/`anyOf`/`allOf` options; a `$ref` into `components/schemas` links to the component. Internal `$ref`s are followed through chains of references; one that cannot be (external, missing, or a cycle) is shown as "Unresolved reference" in its place, never dropped.
