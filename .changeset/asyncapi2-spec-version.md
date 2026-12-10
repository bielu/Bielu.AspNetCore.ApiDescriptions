---
"bielu-aspnetcore-asyncapi": minor
---

AsyncAPI 2.x documents for consumers that read an earlier 2.x version, such as Confluent's AsyncAPI tooling (2.4.0):

- `AsyncApiOptions.SpecVersion` declares an earlier minor version than the writer's (`2.6.0` for `AsyncApiVersion.AsyncApi2_0`, `3.1.0` for `AsyncApiVersion.AsyncApi3_0`), for example `"2.4.0"`, in the served and build-time documents alike. It must be a `major.minor.patch` version with the same major version as `AsyncApiVersion` and no newer than the writer's, or generation fails. The merger and the CLI keep declaring the writer's version. Only the declared version changes: leave out fields the declared version doesn't know, such as a 2.5 server's `tags`.
- A 2.x document without channels is served with an empty `channels` object, which the specification requires and allows to be empty, instead of failing with "AsyncAPI 2.x requires at least one channel".
- `WolverineAsyncApiOptions.IncludeActions(...)` limits a Wolverine document to `AsyncApiAction.Send` (the messages the application routes to an endpoint) or `AsyncApiAction.Receive` (its listeners), with the channels and messages only those operations use.
