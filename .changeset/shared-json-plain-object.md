---
"bielu-aspnetcore-asyncapi": minor
---

`Bielu.Spec.Shared` has a new `JsonNodePlainObjectConverter.ToPlainObject(node, fractions)`, which converts a `JsonNode` tree to dictionaries, lists and primitive values for serializers that take plain .NET objects. `JsonNodeToYamlConverter` and the StreamJsonRpc `rpc.discover` method now share it, instead of each having its own copy.

YAML output changes only for numbers no .NET number type can hold: a number beyond `double`'s range, such as `1e400`, was written as `.inf`, and one that rounds to zero, such as `1e-400`, as `0`. Both are now written as their text in a quoted string.
