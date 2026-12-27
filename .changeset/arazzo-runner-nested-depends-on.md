---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner no longer runs a nested workflow whose `dependsOn` workflows did not succeed earlier in the run. The step that invokes it fails before any call, as starting such a workflow directly did.
