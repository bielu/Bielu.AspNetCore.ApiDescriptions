---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner keeps to the `timeout` of a step that sends a message while the broker bridge does not answer. The step waited for as long as another step’s request for the connections did.
