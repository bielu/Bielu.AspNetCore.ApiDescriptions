---
"bielu-aspnetcore-asyncapi": patch
---

Security: the Scalar `.Aspire` packages now require MessagePack 2.5.315, which refuses malformed LZ4 blocks that could expose pooled memory. Microsoft.OpenApi is updated to 2.13.1 on .NET 10 and 3.11.1 on .NET 11.
