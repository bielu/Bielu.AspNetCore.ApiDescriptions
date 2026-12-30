---
"@bielu/scalar-arazzo-runner": minor
"bielu-aspnetcore-asyncapi": minor
---

The Arazzo runner makes the HTTP calls of a run through Scalar's proxy (`proxyUrl`), when Scalar's own Test Request would. If your page already sets one, it now also receives the credentials and bodies of workflow calls; `WithArazzoRunnerOptions(runner => runner.IgnoreProxy = true)` (`ignoreProxy` in the npm package) keeps calling the APIs directly.
