---
title: Scalar plugins
---

# Scalar plugins

Choose what to show in Scalar, then follow the setup for your app. Use the npm packages with JavaScript or
a static HTML page. Use the ASP.NET Core guides to serve the documents and plugin from your app.

<a id="npm-packages"></a>

## Choose a plugin

<div class="landing-cards">

<div class="landing-card">

### OpenRPC

Browse JSON-RPC methods and call them over HTTP or WebSocket.

[OpenRPC for JavaScript or CDN](../scalar-openrpc.md#without-aspnet-core) · [OpenRPC for ASP.NET Core](../scalar-openrpc.md#setup)

</div>

<div class="landing-card">

### Arazzo

Show the steps and calls in an API workflow.

[Arazzo for JavaScript or CDN](scalar-arazzo.md) · [Arazzo for ASP.NET Core](../arazzo/scalar.md) · [Run workflows](../arazzo/scalar.md#running-workflows)

</div>

<div class="landing-card">

### LikeC4

Browse architecture views and sequence diagrams.

[LikeC4 for JavaScript or CDN](scalar-likec4.md) · [LikeC4 for ASP.NET Core](../likec4-scalar.md)

</div>

<div class="landing-card">

### Messaging consoles

Connect to hubs, call gRPC-Web methods, or publish and tail messages through a server-side broker bridge.

[SignalR](../scalar-consoles.md#signalr-console) · [gRPC](../scalar-consoles.md#grpc-console) · [Message broker](../scalar-consoles.md#broker-console-kafka)

</div>

</div>

The OpenRPC, Arazzo, and LikeC4 plugins require `@scalar/api-reference` 1.80.0 or later.

## Ways to load each package

The packages don't all ship the same entry points. These are the ones a package can be loaded through:

- **ES module import.** Import the factory from the package root and pass its plugin to
  `createApiReference({ plugins: [...] })`.
- **`<script>` bundle** (`dist/plugin.js`). Adds itself to every `Scalar.createApiReference` call on the page. Load it
  after Scalar's own script.
- **Standalone bundle** (`dist/standalone.js`). Scalar and the plugin in one file.
- **`pluginUrls` module** (`dist/scalar-plugin.mjs`). An ES module whose default export is the plugin, for Scalar's
  `pluginUrls` option. This is how the .NET Aspire packages add a plugin to the Scalar container. Use it with
  `createApiReference` from Scalar's ES module build. With `@scalar/api-reference` 1.80.0,
  `window.Scalar.createApiReference` from the CDN `<script>` did not load `pluginUrls` in our tests.

| Package | ES module import | `<script>` bundle | Standalone bundle | `pluginUrls` module |
|---------|------------------|-------------------|-------------------|---------------------|
| `@bielu/scalar-arazzo` | `import { createArazzoPlugin } from '@bielu/scalar-arazzo'` (1.1.0 or later) | `dist/plugin.js` | — | `dist/scalar-plugin.mjs` |
| `@bielu/scalar-arazzo-runner` | `import { createArazzoRunnerPlugin } from '@bielu/scalar-arazzo-runner'` | `dist/plugin.js` | — | `dist/scalar-plugin.mjs` |
| `@bielu/scalar-likec4` | `import { createLikeC4Plugin } from '@bielu/scalar-likec4'` | `dist/plugin.js` | — | `dist/scalar-plugin.mjs` |
| `@bielu/scalar-openrpc` | `import { createOpenRpcPlugin } from '@bielu/scalar-openrpc'` | `dist/plugin.js` | — | `dist/scalar-plugin.mjs` |
| `@bielu/scalar-signalr` | — (the package root is the `<script>` bundle) | `dist/plugin.js` | `dist/standalone.js` | `dist/scalar-plugin.mjs` |
| `@bielu/scalar-grpc` | `import { createGrpcPlugin } from '@bielu/scalar-grpc'` | `dist/plugin.js` | `dist/standalone.js` | `dist/scalar-plugin.mjs` |
| `@bielu/scalar-broker` | `import { createBrokerPlugin } from '@bielu/scalar-broker'`, plus the server bridge | `dist/plugin.js`, plus the server bridge | — | — |

- **Broker.** The console talks to the bridge an ASP.NET Core app mounts with `MapScalarBrokerAssets()` in every
  mode, so it ships no standalone bundle or `pluginUrls` module.
- **SignalR from a static page.** Load `dist/standalone.js`, or load `dist/plugin.js` after Scalar's own script, or
  pass `dist/scalar-plugin.mjs` to `pluginUrls`.
