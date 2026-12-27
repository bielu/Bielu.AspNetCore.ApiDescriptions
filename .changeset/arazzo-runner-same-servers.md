---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner refuses to send to a channel whose servers it cannot tell apart, also when Scalar resolved the references to them. With two servers defined the same, it used the connection of the first.
