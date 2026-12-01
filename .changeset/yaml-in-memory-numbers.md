---
"bielu-aspnetcore-asyncapi": patch
---

`Bielu.Spec.Shared`'s `JsonNodeToYamlConverter` now writes numbers built in memory as numbers. A `JsonValue` created from an `int`, `short`, `float` or other non-`long` number (for example `obj["code"] = 404`) was written as the quoted string `'404'`, and a `Guid` or `DateTime` value was written with its JSON quotes inside the YAML string. This affected YAML written by `Bielu.AspNetCore.AsyncApi.Overlay` and `dotnet-overlay apply` when a value did not come from a parsed document.
