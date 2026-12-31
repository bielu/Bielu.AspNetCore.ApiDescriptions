---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner no longer leaves out the token a call needs because the step sets a `Cookie` header that call can't send: without a proxy, the browser drops it. The credentials that were entered are sent, or asked for before the run.
