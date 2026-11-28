---
"@bielu/scalar-arazzo": patch
"@bielu/scalar-likec4": patch
"bielu-aspnetcore-asyncapi": patch
---

Both plugins' sequence views now lay out to one model, `SequenceLayout` from the private `@bielu/scalar-graph` package: Arazzo's layout moves out of its view into a unit-tested `layoutSequence`, and LikeC4's `sequenceDiagram` returns the same shape. Both views draw exactly what they drew before.
