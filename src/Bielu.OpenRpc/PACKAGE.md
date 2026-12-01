# Bielu.OpenRpc.NET

Object model, writers and validation for the [OpenRPC Specification](https://spec.open-rpc.org/): the
description format for [JSON-RPC 2.0](https://www.jsonrpc.org/specification) APIs, as OpenAPI is for HTTP APIs.

This package is **framework-free**: no ASP.NET Core dependency, so tooling, generators and applications can all
consume it.

## Installation

```sh
dotnet add package Bielu.OpenRpc.NET
```

## What's in it

- The full 1.4 model: `OpenRpcDocument`, `OpenRpcInfo`, `OpenRpcServer`, `OpenRpcMethod`,
  `OpenRpcContentDescriptor`, `OpenRpcError`, `OpenRpcLink`, `OpenRpcExamplePairing`, `OpenRpcExample`,
  `OpenRpcComponents` and the rest. JSON Schemas are kept as `System.Text.Json.Nodes.JsonNode`.
- `OpenRpcReferenceable<T>` for the fields that take either an object or a Reference Object, with implicit
  conversions from both.
- `OpenRpcJsonWriter` and `OpenRpcYamlWriter`, over one `ToJsonNode()` traversal.
- `OpenRpcValidator` for the rules the type system does not enforce: unique method, param and error names or
  codes, required params before optional ones, internal references that resolve to the right component, and
  Specification Extension names.

```csharp
var document = new OpenRpcDocument
{
    OpenRpc = OpenRpcVersion.V1_4.ToVersionString(),
    Info = new OpenRpcInfo { Title = "Calculator", Version = "1.0.0" },
    Methods =
    [
        new OpenRpcMethod
        {
            Name = "add",
            Params =
            [
                new OpenRpcContentDescriptor { Name = "a", Required = true, Schema = new JsonObject { ["type"] = "integer" } },
                new OpenRpcContentDescriptor { Name = "b", Required = true, Schema = new JsonObject { ["type"] = "integer" } },
            ],
            Result = new OpenRpcContentDescriptor { Name = "sum", Schema = new JsonObject { ["type"] = "integer" } },
        },
    ],
};

var diagnostics = OpenRpcValidator.Validate(document);
var json = OpenRpcJsonWriter.Write(document);
```

## Feedback & Contributing

Copyright (c) 2025 Arkadiusz Biel. Released under the [MIT license](https://licenses.nuget.org/MIT).
Bug reports and contributions are welcome at [the GitHub repository](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions).
