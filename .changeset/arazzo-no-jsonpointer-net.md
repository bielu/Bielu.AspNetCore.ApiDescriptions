---
"bielu-aspnetcore-asyncapi": patch
---

`Bielu.Arazzo.NET` no longer depends on `JsonPointer.Net`, whose NuGet packages carry an Open Source Maintenance Fee agreement. JSON Pointers in runtime expressions now follow RFC 6901 more closely: `-` no longer resolves to the last element of an array, and a pointer that starts with a second `#` is reported as malformed.
