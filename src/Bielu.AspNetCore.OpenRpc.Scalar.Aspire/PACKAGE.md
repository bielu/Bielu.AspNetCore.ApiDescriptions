# Bielu.AspNetCore.OpenRpc.Scalar.Aspire

Shows [OpenRPC](https://spec.open-rpc.org) documents in a
[Scalar.Aspire](https://www.nuget.org/packages/Scalar.Aspire) API Reference resource from your .NET Aspire
AppHost, next to the OpenAPI and AsyncAPI documents of the same apps. Each method of the JSON-RPC API gets a
sidebar entry.

## Installation

```sh
dotnet add package Bielu.AspNetCore.OpenRpc.Scalar.Aspire
```

## Usage

```csharp
var calculator = builder.AddProject<Projects.Calculator>("calculator");   // app.MapOpenRpc() serves /openrpc/v1.json

builder.AddScalarApiReference()
    .WithOpenRpc()
    .WithApiReference(calculator, options => options
        .AddOpenRpcDocument("v1", "Calculator"));   // /openrpc/{documentName}.json by default
```

`WithOpenRpc` registers the `@bielu/scalar-openrpc` plugin through Scalar's `PluginUrls` option, which loads it as
an ES module before the API Reference mounts. The Scalar container keeps its own bundle and only the plugin is
added, so it combines with the Arazzo and LikeC4 document types and the SignalR and gRPC consoles on the same
resource.

By default the plugin is loaded from jsDelivr, pinned to the exact npm version released alongside this
package. Pass `pluginUrl:` to load it from somewhere else.

To fetch the document from a custom path, pass `routePattern:`; `{documentName}` in it is replaced with the
document's name, and a pattern without it is used as it is:

```csharp
builder.AddScalarApiReference()
    .WithOpenRpc(pluginUrl: "https://assets.example.com/scalar-openrpc/scalar-plugin.mjs")   // a self-hosted copy
    .WithApiReference(calculator, options => options
        .AddOpenRpcDocument("v1", "Calculator", routePattern: "/rpc/{documentName}.openrpc.json"));
```

> **Requires `@scalar/api-reference` 1.80.0 or later in the Scalar container image**, the first release with
> plugin document types.

## Documentation

- [Full documentation](https://apidescriptions.bielu.pl/)

Copyright (c) 2025 Arkadiusz Biel. Released under the [MIT license](https://licenses.nuget.org/MIT).
