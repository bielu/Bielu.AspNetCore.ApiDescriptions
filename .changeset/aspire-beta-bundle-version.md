---
"bielu-aspnetcore-asyncapi": patch
---

Beta builds of the `.Aspire` Scalar packages (Arazzo, gRPC, SignalR, LikeC4, OpenRPC) now point `DefaultPluginUrl` at the beta npm bundle published with them. Before, a beta pinned the last stable bundle, and for a package with no stable release yet, an npm version that has no plugin module.
