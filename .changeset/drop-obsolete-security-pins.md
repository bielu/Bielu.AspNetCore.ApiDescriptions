---
"bielu-aspnetcore-asyncapi": patch
---

Drop direct dependencies that are no longer needed. The Scalar `.Aspire` packages no longer reference `MessagePack`, because `Aspire.Hosting` now brings in a patched version itself. The gRPC, SignalR, SSE and WebRTC protocol packages and `Bielu.Arazzo.NET.Readers` no longer reference `YamlDotNet`, which they still get through their other dependencies.
