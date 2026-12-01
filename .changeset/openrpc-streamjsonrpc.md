---
"bielu-aspnetcore-asyncapi": minor
---

New package `Bielu.AspNetCore.OpenRpc.StreamJsonRpc`. `options.AddStreamJsonRpcTarget<T>(targetOptions)` describes a StreamJsonRpc target the way `JsonRpc.AddLocalRpcTarget` exposes it:

- `[JsonRpcMethod]` names and `[JsonRpcIgnore]` apply;
- the `JsonRpcTargetOptions` method and parameter name transforms apply;
- single-object parameters are described by their properties, by name;
- methods with named arguments only are by-name.

`jsonRpc.AddOpenRpcDiscovery(services)` adds `rpc.discover` to a connection, returning the served OpenRPC document under any StreamJsonRpc formatter.
