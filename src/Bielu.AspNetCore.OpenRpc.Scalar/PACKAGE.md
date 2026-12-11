# Bielu.AspNetCore.OpenRpc.Scalar

Shows [OpenRPC](https://spec.open-rpc.org) documents in the [Scalar](https://scalar.com/) API Reference in
ASP.NET Core, next to the OpenAPI and AsyncAPI documents of the same app. Each method of the JSON-RPC API gets a
sidebar entry, under the document's title, version, description and servers.

## Installation

```sh
dotnet add package Bielu.AspNetCore.OpenRpc         # AddOpenRpc / MapOpenRpc: generates the document
dotnet add package Bielu.AspNetCore.OpenRpc.Scalar
dotnet add package Scalar.AspNetCore
```

## Usage

```csharp
builder.Services.AddOpenRpc(options => options.WithInfo("Calculator", "1.0.0"));

app.MapOpenRpc();                                         // GET /openrpc/v1.json
app.MapScalarOpenRpcAssets();

app.MapScalarApiReference(options =>
{
    options.AddOpenRpcDocument("v1", "Calculator");       // /openrpc/{documentName}.json by default
    options.WithOpenRpc();
});
```

`routePattern:` sets the URL the document is fetched from, for a document served anywhere else; `{documentName}`
in it is replaced with the document's name. Give `MapScalarOpenRpcAssets` and `WithOpenRpc` the same path to move
the plugin bundle.

> **Requires `Scalar.AspNetCore` 3.0.1 or later**, the first release bundling plugin document types
> (`@scalar/api-reference` 1.80.0, [scalar/scalar#10816](https://github.com/scalar/scalar/pull/10816)).

For the Scalar resource of a .NET Aspire AppHost, use
[Bielu.AspNetCore.OpenRpc.Scalar.Aspire](https://www.nuget.org/packages/Bielu.AspNetCore.OpenRpc.Scalar.Aspire).

## Try it

Each method has a **Try it** console that calls it from the page: over a WebSocket for `ws://`/`wss://` servers
(one shared, long-lived socket per URL), or one `POST` per call for `http://`/`https://` servers. Its params start
from the method's first example pairing, shaped by `paramStructure`; **Check connection** calls `rpc.discover`.

> **CORS:** an HTTP JSON-RPC server on another origin than the Scalar page must allow the call, or the browser blocks
> it:
>
> ```csharp
> builder.Services.AddCors(o => o.AddPolicy("scalar", p => p
>     .WithOrigins("https://docs.example.com").AllowAnyHeader().WithMethods("POST")));
> app.UseCors("scalar");
> ```

## Documentation

- [Full documentation](https://apidescriptions.bielu.pl/)

Copyright (c) 2025 Arkadiusz Biel. Released under the [MIT license](https://licenses.nuget.org/MIT).
