---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner fills in a new UUID for each run also when the inputs are edited as JSON. Two runs sent the same one, so the second could take the first one’s messages for its own.
