---
"bielu-aspnetcore-asyncapi": patch
---

`dotnet arazzo impact` fails on an Arazzo document the reader reports errors for (for example `workflows` given as an object), instead of comparing the partial document and reporting no affected steps.
