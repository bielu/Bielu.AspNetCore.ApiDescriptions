# OpenRPC in Scalar

The Scalar OpenRPC plugin shows OpenRPC documents next to OpenAPI and AsyncAPI ones: methods with params, results, errors, examples, and components, a filter box, deep links, and a **Try it** console that calls methods from the page.

It needs `@scalar/api-reference` 1.80.0 or later. `Scalar.AspNetCore` bundles it from 3.0.1; for Aspire, the container image must bundle it (`Scalar.Aspire` 1.0.2 or later).

## ASP.NET Core

```bash
dotnet add package Bielu.AspNetCore.OpenRpc.Scalar
dotnet add package Scalar.AspNetCore
```

```csharp
app.MapOpenRpc();             // GET /openrpc/v1.json
app.MapScalarOpenRpcAssets(); // GET /bielu/scalar/openrpc/plugin.js

app.MapScalarApiReference(options => options
    .AddOpenRpcDocument("v1", "Calculator") // /openrpc/{documentName}.json by default; routePattern: for another
    .WithOpenRpc());
```

A custom asset path must be the same in `MapScalarOpenRpcAssets("/assets/openrpc")` and `WithOpenRpc("/assets/openrpc")`.

## .NET Aspire

```bash
dotnet add package Bielu.AspNetCore.OpenRpc.Scalar.Aspire
```

```csharp
var calculator = builder.AddProject<Projects.Calculator>("calculator");

builder.AddScalarApiReference()
    .WithOpenRpc() // plugin from jsDelivr, pinned; pluginUrl: to host it yourself
    .WithApiReference(calculator, options => options.AddOpenRpcDocument("v1", "Calculator"));
```

It combines with the Arazzo and LikeC4 document types and the SignalR and gRPC consoles on the same resource.

## Without .NET

Install `@scalar/api-reference` and `@bielu/scalar-openrpc` from npm and add the plugin to Scalar's `plugins`; see <https://apidescriptions.bielu.pl/articles/scalar-openrpc.html> for the module and CDN entry points.

## Try it

- The server URL's scheme picks the transport: `ws://`/`wss://` opens one WebSocket per server, shared across methods, with responses matched by `id`; `http://`/`https://` sends one `POST` per call.
- **Check connection** calls `rpc.discover`, so add it to the server (see the main skill).
- **CORS:** an HTTP JSON-RPC server on another origin must allow the preflight for `POST` with `Content-Type: application/json`. WebSockets are not subject to CORS, but the server may check `Origin`. A server on the same origin as the Scalar page needs neither.
- The console calls the real server from the user's browser. Point it at a development or test server, not production, unless the user decides otherwise.

## Before installing

`@bielu/scalar-openrpc` is listed under Scalar's Community Plugins, published by Arkadiusz Biel (`bielu`) under the MIT license from <https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions>. It is not delivered, reviewed, or supported by Scalar; report issues to this repository. It is pre-1.0; look up the current version with `npm view @bielu/scalar-openrpc version` and pin it exactly when loading by URL.

## Known limit

Scalar's search dialog (`Ctrl K`) does not index plugin document types, so it does not find OpenRPC methods. Use the plugin's filter box.
