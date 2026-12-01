---
"bielu-aspnetcore-asyncapi": minor
---

New package `Bielu.OpenRpc.NET`: a framework-free object model for the [OpenRPC Specification](https://spec.open-rpc.org/) (1.0.x to 1.4.x), the description format for JSON-RPC 2.0 APIs. It writes documents as JSON (`OpenRpcJsonWriter`) or YAML (`OpenRpcYamlWriter`). `OpenRpcValidator` checks the rules the types cannot:

- method names, param names and error codes are unique;
- required params come before optional ones;
- internal `$ref`s resolve to the right section of `components`;
- extension fields start with `x-`.

It warns about method names using the reserved `rpc.` prefix (other than `rpc.discover`), error codes in JSON-RPC's reserved range, undefined server URL variables, and example results on methods without a result.
