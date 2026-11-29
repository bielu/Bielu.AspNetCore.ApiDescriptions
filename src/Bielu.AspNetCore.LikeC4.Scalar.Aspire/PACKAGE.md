# Bielu.AspNetCore.LikeC4.Scalar.Aspire

Draws the views of a [LikeC4](https://likec4.dev) architecture model in a
[Scalar.Aspire](https://www.nuget.org/packages/Scalar.Aspire) API Reference resource from your .NET Aspire
AppHost, next to the API documents they describe.

## Installation

```sh
dotnet add package Bielu.AspNetCore.LikeC4.Scalar.Aspire
```

## Usage

```csharp
var api = builder.AddProject<Projects.MyApi>("api");   // serves /architecture.likec4.json as a static file

builder.AddScalarApiReference()
    .WithLikeC4()
    .WithApiReference(api, options => options
        .AddDocument("v1")
        .AddLikeC4Document("architecture", "Architecture"));   // /{documentName}.likec4.json by default
```

The model is the JSON `likec4 export json` writes, already laid out. `WithLikeC4` registers the
`@bielu/scalar-likec4` plugin through Scalar's `PluginUrls` option, which loads it as an ES module before the API
Reference mounts. The Scalar container keeps its own bundle and only the plugin is added, so it combines with the
Arazzo document type and the SignalR and gRPC consoles on the same resource.

By default the plugin is loaded from jsDelivr, pinned to the exact npm version released alongside this
package. Pass `pluginUrl:` to load it from somewhere else.

To fetch the model from a custom path, pass `routePattern:`; `{documentName}` in it is replaced with the model's
name, and a pattern without it is used as it is:

```csharp
builder.AddScalarApiReference()
    .WithLikeC4(pluginUrl: "https://assets.example.com/scalar-likec4/scalar-plugin.mjs")   // a self-hosted copy
    .WithApiReference(api, options => options
        .AddLikeC4Document("architecture", "Architecture", routePattern: "/docs/{documentName}.json"));
```

> **Requires `@scalar/api-reference` 1.80.0 or later in the Scalar container image**, the first release with
> plugin document types.

## Documentation

- [LikeC4 for Scalar](https://apidescriptions.bielu.pl/articles/npm/scalar-likec4.html)
- [Full documentation](https://apidescriptions.bielu.pl/)

Copyright (c) 2025 Arkadiusz Biel. Released under the [MIT license](https://licenses.nuget.org/MIT).
