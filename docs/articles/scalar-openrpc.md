# OpenRPC in Scalar

Browse OpenRPC documents alongside OpenAPI and AsyncAPI, inspect method parameters and results, and call
JSON-RPC methods from the **Try it** console.

- [JavaScript or CDN](#without-aspnet-core) if you already have an OpenRPC document.
- [ASP.NET Core](#setup) to generate and serve a document from your app.
- [.NET Aspire](#net-aspire) to add the plugin to an existing Scalar resource.

The plugin requires `@scalar/api-reference` 1.80.0 or later. The ASP.NET Core package uses
`Scalar.AspNetCore` 3.0.1 or later, which bundles the required version.

## Without ASP.NET Core

### HTML with CDN scripts

Save the example as `index.html` and open it in a browser. It uses a small inline OpenRPC document so you
can verify the plugin before connecting a server.

```html
<!doctype html>
<html lang="en">
  <head>
    <meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <title>OpenRPC Calculator</title>
  </head>
  <body>
    <div id="app"></div>
    <script src="https://cdn.jsdelivr.net/npm/@scalar/api-reference@1.80.0"></script>
    <script src="https://cdn.jsdelivr.net/npm/@bielu/scalar-openrpc@0.1.0/dist/plugin.js"></script>
    <script>
      Scalar.createApiReference('#app', {
        sources: [{
          title: 'Calculator',
          content: {
            openrpc: '1.3.2',
            info: { title: 'Calculator', version: '1.0.0' },
            methods: [{
              name: 'add',
              params: [
                { name: 'a', required: true, schema: { type: 'number' } },
                { name: 'b', required: true, schema: { type: 'number' } },
              ],
              result: { name: 'sum', schema: { type: 'number' } },
            }],
          },
        }],
      })
    </script>
  </body>
</html>
```

The Scalar sidebar should show the Calculator's `add` method. To use your own OpenRPC document, replace
`content` with `url: '/openrpc/v1.json'` and serve the page alongside that document. To send a request from
**Try it**, the browser also needs to reach your JSON-RPC server. See [Try it](#try-it) for transport and CORS details.

### JavaScript app with npm

The plugin is published to npm as [`@bielu/scalar-openrpc`](https://www.npmjs.com/package/@bielu/scalar-openrpc):

```bash
npm install @scalar/api-reference @bielu/scalar-openrpc
```

```js
import { createApiReference } from '@scalar/api-reference'
import '@scalar/api-reference/style.css'
import { createOpenRpcPlugin } from '@bielu/scalar-openrpc'

createApiReference('#app', {
  sources: [{ title: 'Calculator', url: '/openrpc/v1.json' }],
  plugins: [createOpenRpcPlugin()],
})
```

`dist/plugin.js` is a `<script>` bundle that adds the plugin to every `Scalar.createApiReference` call on the page,
and `dist/scalar-plugin.mjs` a module for Scalar's `pluginUrls`. See [Scalar plugin loading options](npm/overview.md) for how each
entry point is loaded.

## Setup

Use this setup in an ASP.NET Core app with an existing JSON-RPC target. Replace the calculator class and
server URL with your own. To run a complete app with a live endpoint, use the [JsonRpcCalculator example](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/src/examples/JsonRpcCalculator).

```sh
dotnet add package Bielu.AspNetCore.OpenRpc.Scalar
dotnet add package Scalar.AspNetCore
```

```csharp
builder.Services.AddOpenRpc(options => options
    .WithInfo("Calculator", "1.0.0")
    .AddServer("ws://localhost:5280/rpc")
    .AddMethods<Calculator>());

var app = builder.Build();

app.MapOpenRpc();                                       // GET /openrpc/v1.json
app.MapScalarOpenRpcAssets();                           // GET /bielu/scalar/openrpc/plugin.js

app.MapScalarApiReference(options => options
    .AddOpenRpcDocument("v1", "Calculator")             // /openrpc/{documentName}.json by default
    .WithOpenRpc());
```

`AddOpenRpcDocument` adds the document `MapOpenRpc()` serves as one of Scalar's sources, and `WithOpenRpc` loads the
plugin on the page. Any source whose `openrpc` is a version string and whose `methods` is an array is shown by the
plugin; OpenAPI and AsyncAPI sources added next to it are shown by Scalar as usual.

The [JsonRpcCalculator example](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/src/examples/JsonRpcCalculator)
is wired this way: run it and open `http://localhost:5280/scalar`.

### From a custom path

**The document at another route.** `routePattern` is the URL Scalar fetches the document from. `{documentName}` in
it is replaced with the document's name, and a pattern without the placeholder is used as it is:

```csharp
options
    .AddOpenRpcDocument("v1", "Calculator", isDefault: true)
    .AddOpenRpcDocument("legacy", "Legacy", routePattern: "/rpc/{documentName}.openrpc.json");   // /rpc/legacy.openrpc.json
```

**The plugin bundle at another path.** `MapScalarOpenRpcAssets` and `WithOpenRpc` take the same base path, so give
both the same value:

```csharp
app.MapScalarOpenRpcAssets("/assets/openrpc");          // serves /assets/openrpc/plugin.js

app.MapScalarApiReference(options => options
    .AddOpenRpcDocument("v1", "Calculator")
    .WithOpenRpc("/assets/openrpc"));
```

## What it shows

![The summarize method of the JsonRpcCalculator example in Scalar: the methods and components in the sidebar, the by-name param structure, the values and decimals params, and the result linking to the Statistics schema](../images/openrpc/scalar-openrpc-method.jpg)

The page opens with the document's title, version, description and servers. Under it:

- **Methods**, in document order, each with a sidebar entry: summary, description, deprecation, tags, how it takes
  its params (`paramStructure`: by name, by position, or either), the params in order with their schemas, the
  result, the errors, servers, links and `x-*` extensions. Each example pairing shows its params and result side by
  side, with the JSON-RPC request they make.
- **References.** Internal `$ref`s (`#/components/...`) are followed, through chains of references, and link to the
  component they point at. A reference that cannot be followed, because it is external, points at nothing or is part
  of a cycle, reads as **Unresolved reference** in its place, with the reason. It is never dropped silently.
- **Components.** A Components entry in the sidebar, with an entry per group (schemas, content descriptors, errors,
  examples, example pairings, links, tags, and any other group the document has) and per component under it. A
  schema is shown as a schema, a content descriptor as a param, an error by its code, message and data, an example by
  its value, an example pairing by its params and result, and a link by the method it calls.

![The calculator's components: Components, Schemas and Statistics in the sidebar, and the Statistics schema with its count, min, max and mean properties](../images/openrpc/scalar-openrpc-components.jpg)

### Filtering the page

A filter box at the top of the page narrows the methods, by name, summary and tags, and the components, by group and
name. It says how many of each it left.

![The filter box with "sum" typed in: "1 of 5 methods, 0 of 1 component", and only the summarize method left on the page](../images/openrpc/scalar-openrpc-filter.jpg)

The filter box stands in for Scalar's own search. As of `@scalar/api-reference` 1.80.0, the search dialog
(`⌘K`/`Ctrl K`) indexes only Scalar's own OpenAPI and AsyncAPI entries: plugin document types get no search hook, and
their sidebar entries are typed `plugin`, which the index skips. So that dialog does not list OpenRPC methods or
components.

### Deep links

Each method and component is a sidebar entry, so Scalar gives it a URL, scrolls to it and selects it, as for an
OpenAPI operation. A link to a component from a method, or a URL pointing at either, lands on it; a section the
filter hides is shown first, by clearing the filter. The sidebar also follows the page while scrolling. In the
calculator, `/scalar/#method/summarize` opens the `summarize` method and `/scalar/#components/schemas/Statistics` the
`Statistics` schema.

## Try it

Each method has a **Try it** button that opens a console calling it from the page. The console starts from the
method's server URL, which can be edited: a picker chooses among several servers, and each server variable gets
a field. A method whose document lists no server takes a URL typed in.

The URL's scheme picks the transport:

| Scheme | Transport |
| --- | --- |
| `ws://`, `wss://` | A WebSocket per server URL, shared by every method of the page and kept open across calls (**Connect**/**Disconnect**). Responses are matched to requests by `id`, and messages the server sends on its own, such as notifications, show in the log. |
| `http://`, `https://` | One `POST` with an `application/json` body per call. |

The params start from the method's first example pairing (a picker chooses another when there are several), or else
from its param schemas. They are written as an object (by name) or an array (by position) following
`paramStructure`; a method that takes either can be switched. Numbers typed into the editor retain their precision
when switching shapes and when sending the request. **↺ Reset** restores the prefill.

- **Send** shows the result, or the error with its code, message and data, and adds the call to the request and
  response log under it.
- **Send as a notification** sends the call with no `id`: a JSON-RPC server answers a notification with nothing, so the
  console shows the call as sent, with no result. Methods without a `result` always use this mode.
- **Check connection** calls `rpc.discover`, the method OpenRPC reserves for returning the document, to check the
  server answers. `AddOpenRpcDiscovery()` adds it to a StreamJsonRpc connection (see [OpenRPC](openrpc.md)).

![The console of the summarize method after a call: the WebSocket to ws://localhost:5280/rpc open, the params {"values": [1, 2, 4], "decimals": 2}, the result with count 3, min 1, max 4 and mean 2.33, and the request and response in the log](../images/openrpc/scalar-openrpc-console.jpg)

> [!NOTE]
> **CORS.** The browser lets the page call an HTTP JSON-RPC server on another origin only when that server allows
> it: it must answer the `OPTIONS` preflight for a `POST` with `Content-Type: application/json`. In ASP.NET Core:
>
> ```csharp
> builder.Services.AddCors(o => o.AddPolicy("scalar", p => p
>     .WithOrigins("https://docs.example.com").AllowAnyHeader().WithMethods("POST")));
> app.UseCors("scalar");
> ```
>
> WebSockets are not subject to CORS, but a server may still check the `Origin` header of the handshake. A server on
> the same origin as the Scalar page, like the calculator's `/rpc`, needs neither.

## .NET Aspire

For the Scalar resource of a .NET Aspire AppHost, `Bielu.AspNetCore.OpenRpc.Scalar.Aspire` registers the plugin
through Scalar's `PluginUrls` option. By default it loads `dist/scalar-plugin.mjs` from jsDelivr, pinned to the npm
version released with the package:

```sh
dotnet add package Bielu.AspNetCore.OpenRpc.Scalar.Aspire
```

```csharp
var calculator = builder.AddProject<Projects.Calculator>("calculator");   // app.MapOpenRpc() serves /openrpc/v1.json

builder.AddScalarApiReference()
    .WithOpenRpc()
    .WithApiReference(calculator, options => options
        .AddOpenRpcDocument("v1", "Calculator"));
```

`routePattern:` on `AddOpenRpcDocument` works as above, against the project that serves the document.
`WithOpenRpc(pluginUrl:)` loads the plugin module from any URL instead of jsDelivr, for example a copy you host where
the CDN is unreachable:

```csharp
builder.AddScalarApiReference()
    .WithOpenRpc(pluginUrl: "https://assets.example.com/scalar-openrpc/scalar-plugin.mjs")
    .WithApiReference(calculator, options => options
        .AddOpenRpcDocument("v1", "Calculator", routePattern: "/rpc/{documentName}.openrpc.json"));
```

The Scalar container keeps its own bundle and only the plugin is added, so it combines with the Arazzo and LikeC4
document types and the SignalR and gRPC consoles on the same resource. The container image must bundle
`@scalar/api-reference` 1.80.0 or later. The Try it console runs in the browser, so the JSON-RPC server's URL in the
document must be one the browser can reach.
