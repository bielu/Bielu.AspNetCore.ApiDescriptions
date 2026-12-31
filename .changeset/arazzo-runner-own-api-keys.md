---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The run details of the Arazzo runner hide an API key a step sets itself, such as one from a sign-in step, wherever its value turns up. Only the keys entered in Scalar were hidden in the request.
