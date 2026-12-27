---
"@bielu/scalar-arazzo-runner": minor
"bielu-aspnetcore-asyncapi": minor
---

The Arazzo runner runs the workflows in a workflow's `dependsOn` first, each once per run, and gives their inputs and outputs as `$workflows.<id>`. It asks for the required inputs that have no default. Before, such a workflow failed.
