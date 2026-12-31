---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner also listens in time on a channel whose address comes from a workflow in `dependsOn` that ran already, when a workflow that runs later receives from it. A message an earlier step had sent was missed.
