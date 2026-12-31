---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner listens on a channel with parameters in its address as soon as that is known, also when a workflow receives from it that only runs later, as a step or by a `goto`. A message an earlier step had sent was missed.
