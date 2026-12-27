---
"bielu-aspnetcore-asyncapi": minor
---

Add `Bielu.AspNetCore.Arazzo.Scalar.Runner`, which lets readers run Arazzo workflows from Scalar. `MapScalarArazzoRunnerAssets()` serves the plugin and `WithArazzoRunner()` loads it, next to `WithArazzo()`. Without it, workflows are only shown.
