# Bielu.AspNetCore.OpenRpc

ASP.NET Core integration for the [OpenRPC Specification](https://spec.open-rpc.org/), the description format for
JSON-RPC 2.0 APIs. It generates an OpenRPC document from the class your JSON-RPC server exposes, serves it with
`MapOpenRpc()`, writes it at build time with `dotnet getdocument`, and returns it from `rpc.discover`.

## Installation

```sh
dotnet add package Bielu.AspNetCore.OpenRpc
```

## Usage

```csharp
builder.Services.AddOpenRpc(options => options
    .WithInfo("Calculator", "1.0.0")
    .AddServer("ws://localhost:5000/rpc")
    .AddMethods<Calculator>());

var app = builder.Build();
app.MapOpenRpc(); // /openrpc/v1.json
```

Each public instance method becomes a method of the document: parameters become params, the return type (tasks
unwrapped) the result, and object types become schemas in `components/schemas`. Describe methods further with
`[OpenRpcMethod]`, `[OpenRpcError]`, and ASP.NET Core's `[EndpointSummary]`, `[EndpointDescription]`, `[Tags]`,
`[ExcludeFromDescription]` and `[Obsolete]`.

The document is validated against the specification when it is built, and is listed by the API catalog and the MCP
server next to the app's other API descriptions.

## Documentation

- [OpenRPC](https://apidescriptions.bielu.pl/articles/openrpc.html)
- [Full documentation](https://apidescriptions.bielu.pl/)

## Feedback & Contributing

Copyright (c) 2025 Arkadiusz Biel. Released under the [MIT license](https://licenses.nuget.org/MIT).
Bug reports and contributions are welcome at [the GitHub repository](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions).
