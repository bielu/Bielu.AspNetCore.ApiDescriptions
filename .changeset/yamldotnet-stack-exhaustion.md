---
"bielu-aspnetcore-asyncapi": patch
---

Update YamlDotNet to 18.1.2, which addresses GHSA-r5w3-c3gf-w53h (a small YAML document could crash the process), and reference it directly from the packages that otherwise bring in an older version through ByteBard.AsyncAPI.NET.Readers or Aspire.Hosting. A YAML document with an alias that refers to a node containing it is now rejected with an error instead of overflowing the stack.
