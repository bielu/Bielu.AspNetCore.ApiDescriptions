---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner follows the new answer when a `retry` action first runs a step with `x-ask`: rejecting no longer repeats the call that was approved before. It does not repeat the failed step either when the step or workflow the `retry` names fails or cannot be found.
