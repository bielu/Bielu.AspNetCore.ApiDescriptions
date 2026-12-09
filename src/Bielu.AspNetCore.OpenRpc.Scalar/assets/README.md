# @bielu/scalar-openrpc

An [OpenRPC](https://spec.open-rpc.org) document type for the [Scalar API Reference](https://github.com/scalar/scalar/tree/main/packages/api-reference)
(1.80.0 or later). It shows the methods of a JSON-RPC API next to the OpenAPI and AsyncAPI documents of the
same app:

- each method gets a sidebar entry, in document order, and the components one more, with an entry per
  component group and per component under it;
- the document's title, version, description and servers head the page;
- each method shows its summary, description, deprecation, tags, how it takes its params (`paramStructure`),
  its params in order with their schemas, its result, errors, servers, links and `x-*` extensions;
- each example pairing shows its params and result side by side, with the JSON-RPC request they make;
- internal `$ref`s are followed, through chains; one that cannot be (external, missing, or a cycle) reads as
  "Unresolved reference" in place, never dropped;
- a Components page shows the schemas, content descriptors, errors, examples, example pairings, links and tags
  (and any other group the document has), each component anchored at `<documentId>/components/<group>/<name>`.
  A reference links there; following it, or a URL pointing at it, scrolls there and selects its sidebar entry;
- a filter box at the top of the page narrows the methods (by name, summary and tags) and the components (by
  group and name).

Scalar's own search (the `⌘K`/`Ctrl K` dialog) does not list OpenRPC methods or components, so the filter box
stands in for it. As of `@scalar/api-reference` 1.80.0 that search indexes only Scalar's own OpenAPI and AsyncAPI
entries: plugin document types get no search hook, and their sidebar entries are typed `plugin`, which the index
skips.

## Try it

Each method has a **Try it** console that calls it from the page. The server's URL scheme picks the transport:

- `ws://` / `wss://`: one WebSocket per server URL, shared by every method and kept open across calls
  (Connect/Disconnect). Responses are matched to requests by `id`; the server's own notifications show in the log.
- `http://` / `https://`: one `POST` with an `application/json` body per call.

The params start from the method's first example pairing, else from its param schemas, as an object (by name) or an
array (by position) following `paramStructure`. A call can go out as a notification (no `id`, no response).
**Check connection** calls `rpc.discover`.

> **CORS:** the browser only lets the page call an HTTP server on another origin when that server allows it: it must
> answer the `OPTIONS` preflight for `POST` with `Content-Type: application/json` (in ASP.NET Core, `AddCors` +
> `UseCors` with `WithOrigins(...)`, `AllowAnyHeader()` and `WithMethods("POST")`). WebSockets are not subject to
> CORS, but a server may still check the `Origin` header.

Any source whose `openrpc` is a version string and whose `methods` is an array is claimed.

```bash
npm install @scalar/api-reference @bielu/scalar-openrpc
```

```js
import { createApiReference } from '@scalar/api-reference'
import '@scalar/api-reference/style.css'
import { createOpenRpcPlugin } from '@bielu/scalar-openrpc'

createApiReference('#app', {
  sources: [
    { title: 'Calculator', url: '/openrpc/v1.json' },
    { title: 'Orders API', url: '/asyncapi/orders.json' },
  ],
  plugins: [createOpenRpcPlugin()],
})
```

The package also ships:

- **`dist/plugin.js`**: a `<script>` bundle that adds the plugin to every `Scalar.createApiReference` call
  on the page;
- **`dist/scalar-plugin.mjs`**: a module for Scalar's `pluginUrls`.

For ASP.NET Core, the [Bielu.AspNetCore.OpenRpc.Scalar](https://www.nuget.org/packages/Bielu.AspNetCore.OpenRpc.Scalar)
NuGet package embeds and serves this bundle.
