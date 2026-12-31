---
"@bielu/scalar-arazzo-runner": minor
"bielu-aspnetcore-asyncapi": minor
---

`Observe()` on an Arazzo step, written as `x-observe`, marks a message that others exchange. The Arazzo runner waits to see it on the channel, instead of sending it, and leaves it for the step that receives it. A correlation id on such a step is no longer reported by `BARAZZO005` or the document validation.
