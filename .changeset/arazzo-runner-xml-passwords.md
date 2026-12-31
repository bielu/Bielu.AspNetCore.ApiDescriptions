---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The run details of the Arazzo runner hide a password inside XML too when it has characters XML escapes, such as `&` or `<`. What is sent was and is the password itself.
