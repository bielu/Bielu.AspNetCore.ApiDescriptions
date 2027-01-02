---
"bielu-aspnetcore-asyncapi": patch
---

`Bielu.Overlay.NET` evaluates JSONPath with `Meziantou.Framework.JsonPath` (MIT) instead of `JsonPath.Net`, whose NuGet packages carry an Open Source Maintenance Fee agreement. It follows RFC 9535 more strictly, so check overlay targets that use these:

- `^` and `$` in a `match()` or `search()` pattern are ordinary characters, not anchors. `match()` always covers the whole value, so use `match(@.name, 'x-.*')` instead of `search(@.name, '^x-')`.
- `match()` covers the whole value for patterns with alternatives too: `match(@.name, 'a|b')` no longer selects `abc`.
- A few malformed paths are now errors, such as spaces inside the brackets of a name or index compared in a filter (`@[ 0 ] == 1`).
