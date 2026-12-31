# Arazzo in Scalar

`Bielu.AspNetCore.Arazzo.Scalar` renders Arazzo documents in the Scalar API Reference, on the same page as the OpenAPI and AsyncAPI documents their steps call: each workflow and step in the sidebar, a flowchart per workflow, and links from each step to the operation or channel it calls.

It needs `@scalar/api-reference` 1.80.0 or later (Scalar's plugin `documentTypes` API). `Scalar.AspNetCore` bundles it from 3.0.1, and `Scalar.Aspire` 1.0.2 or later ships it in the container image. An older Scalar shows an Arazzo source as an empty OpenAPI document.

## ASP.NET Core

```bash
dotnet add package Bielu.AspNetCore.Arazzo.Scalar
```

```csharp
app.MapOpenApi();
app.MapAsyncApi();
app.MapArazzo();
app.MapScalarArazzoAssets(); // serves /bielu/scalar/arazzo/plugin.js

app.MapScalarApiReference(options => options
    .AddDocument("v1", "Orders")
    .AddAsyncApiDocument("v1", "Events")
    .AddArazzoDocument("v1", "Workflows") // the document MapArazzo() serves
    .WithArazzo());
```

`WithArazzoOptions(arazzo => ...)` enables the plugin with options instead of `WithArazzo()`. The options name `x-` extensions the views read: `EndLabelExtension`, the Pages view's `PagesExtension`, `PageExtension`, and `LabelExtension`, and the Sequence view's `ActorExtension` and `ActorsExtension`. Each value must be `x-` followed by a name; .NET throws for anything else.

## .NET Aspire

```bash
dotnet add package Bielu.AspNetCore.Arazzo.Scalar.Aspire
```

```csharp
var api = builder.AddProject<Projects.Orders>("api");

builder.AddScalarApiReference()
    .WithArazzo()
    .WithApiReference(api, options => options
        .AddDocument("v1", "Orders")
        .AddArazzoDocument("v1", "Workflows"));
```

The plugin is loaded through `PluginUrls` from jsDelivr, pinned to the `@bielu/scalar-arazzo` version released with the package; pass `pluginUrl:` to load it from elsewhere. The app itself does not need `Bielu.AspNetCore.Arazzo.Scalar` in this setup.

## Running workflows from the page

Opt-in: a **Run** button on every workflow, which makes real HTTP calls from the reader's browser and sends real Kafka messages through the broker bridge.

- ASP.NET Core: add `Bielu.AspNetCore.Arazzo.Scalar.Runner`, then `app.MapScalarArazzoRunnerAssets()` and `.WithArazzoRunner()` next to `.WithArazzo()`.
- Aspire AppHost: add `Bielu.AspNetCore.Arazzo.Scalar.Runner.Aspire` and call `.WithArazzoRunner()` next to `.WithArazzo()` on the Scalar resource. For Kafka steps use `.WithArazzoRunnerOptions(runner => runner.BrokerPath = "http://localhost:5000/bielu/scalar/broker")` instead: an absolute URL of the app, which has to allow the page with CORS.

Cookie parameters (`in: cookie`) and API keys in a cookie are only sent through a Scalar proxy (`ProxyUrl`); the proxy built into the Scalar.Aspire container does not send them. Cookies the browser itself has for the page's own origin need no proxy.

## Without .NET

```bash
npm install @scalar/api-reference @bielu/scalar-arazzo
```

```ts
import { createArazzoPlugin } from '@bielu/scalar-arazzo'

Scalar.createApiReference('#app', {
  sources: [
    { title: 'Pets', url: '/openapi/v1.json' },
    { title: 'Workflows', url: '/arazzo/v1.json' },
  ],
  plugins: [createArazzoPlugin()],
})
```

`@bielu/scalar-arazzo` 1.1.0 or later is needed for this `import` and for the Pages view.

## Before installing

`@bielu/scalar-arazzo` is listed under Scalar's Community Plugins, published by Arkadiusz Biel (`bielu`) under the MIT license from <https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions>. It is not delivered, reviewed, or supported by Scalar; report issues to this repository. Look up the current version with `npm view @bielu/scalar-arazzo version`, and pin an exact version when loading it by URL.

## Verify

- Each workflow appears in the sidebar with its steps, and the flowchart renders.
- A step links to its operation or channel in the OpenAPI or AsyncAPI source on the same page. A step whose link goes nowhere usually names a source that is not added to the reference.
