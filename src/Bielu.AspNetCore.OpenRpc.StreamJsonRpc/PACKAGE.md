# Bielu.AspNetCore.OpenRpc.StreamJsonRpc

[StreamJsonRpc](https://github.com/microsoft/vs-streamjsonrpc) adapter for
[Bielu.AspNetCore.OpenRpc](https://www.nuget.org/packages/Bielu.AspNetCore.OpenRpc): describes a JSON-RPC target in
an OpenRPC document exactly as StreamJsonRpc exposes it, and adds `rpc.discover` to a `JsonRpc` connection.

## Installation

```sh
dotnet add package Bielu.AspNetCore.OpenRpc.StreamJsonRpc
```

## Usage

Pass the same `JsonRpcTargetOptions` to the document and to the connection, so the document names methods and params
the way the server dispatches them:

```csharp
var targetOptions = new JsonRpcTargetOptions { MethodNameTransform = CommonMethodNameTransforms.CamelCase };

builder.Services.AddOpenRpc(options => options.AddStreamJsonRpcTarget<Calculator>(targetOptions));

// For each connection:
var jsonRpc = new JsonRpc(new WebSocketMessageHandler(socket));
jsonRpc.AddLocalRpcTarget(calculator, targetOptions);
jsonRpc.AddOpenRpcDiscovery(app.Services); // rpc.discover returns the OpenRPC document
jsonRpc.StartListening();
```

StreamJsonRpc's rules are followed:

- `[JsonRpcMethod("name")]` names a method, and `[JsonRpcIgnore]` leaves one out, set on the method or on the interface method it implements.
- `[JsonRpcParameter("name")]` names a parameter.
- `MethodNameTransform` and `ParameterNameTransform` apply, to explicit names too.
- `UseSingleObjectParameterDeserialization` describes the single parameter's properties as by-name params.
- `ClientRequiresNamedArguments` makes the method by-name.

`[OpenRpcMethod]`, `[OpenRpcError]` and ASP.NET Core's endpoint attributes describe the rest. `[OpenRpcMethod]` does not rename a method here, since StreamJsonRpc does not read it.

## Feedback & Contributing

Copyright (c) 2025 Arkadiusz Biel. Released under the [MIT license](https://licenses.nuget.org/MIT).
Bug reports and contributions are welcome at [the GitHub repository](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions).
