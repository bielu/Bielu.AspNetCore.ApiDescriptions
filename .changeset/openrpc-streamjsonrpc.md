---
"bielu-aspnetcore-asyncapi": minor
---

New package `Bielu.AspNetCore.OpenRpc.StreamJsonRpc`. `options.AddStreamJsonRpcTarget<T>(targetOptions)` describes a StreamJsonRpc target the way `JsonRpc.AddLocalRpcTarget` exposes it:

- `[JsonRpcMethod]` names and `[JsonRpcIgnore]` apply, also when set on the interface method a target method implements;
- `[JsonRpcParameter]` names apply;
- the `JsonRpcTargetOptions` method and parameter name transforms apply, to explicit names too;
- single-object parameters are described by the properties deserialization fills, by name, keeping each property's own converter in its schema;
- methods with named arguments only are by-name.

`jsonRpc.AddOpenRpcDiscovery(services)` adds `rpc.discover` to a connection, returning the served OpenRPC document under any StreamJsonRpc formatter. Numbers stay exact where a .NET number type holds them. A fraction only `decimal` holds is a string under MessagePack, and a number beyond `double`'s range, or that `double` would turn into zero, is returned as its JSON text.
