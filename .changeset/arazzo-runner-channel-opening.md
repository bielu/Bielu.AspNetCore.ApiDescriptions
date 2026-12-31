---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner listens on a channel whose address the inputs give before it runs the workflows the workflow depends on, so it no longer misses a message those have sent. It also no longer connects to a hub at the literal `{placeholder}` while the value is still to come from an earlier step.
