---
"bielu-aspnetcore-asyncapi": patch
---

Security: YAML documents whose aliases form a cycle, or expand to an excessive size or depth, are now refused before they are read, by the Arazzo, Overlay and OpenRPC readers, the AsyncAPI merger and the command-line tools. The merger skips such a source, as it does one that is unavailable. An alias placed before its anchor, which YAML does not allow, is refused as well. `Bielu.Spec.Shared` exposes the check as `YamlAliasGuard.ThrowIfUnsafe`. ByteBard.AsyncAPI.NET is updated to 4.0.2, which fixes the same problem in its reader.
