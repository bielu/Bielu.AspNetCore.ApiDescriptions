---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner passes on what the reader answered in a nested workflow: `$workflows.<id>.inputs` had the inputs that workflow was called with, so the calling workflow could go on as if nothing was answered.
