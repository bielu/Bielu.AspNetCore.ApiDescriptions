---
name: api-discovery
description: Make an ASP.NET Core app's API descriptions discoverable with the Bielu.AspNetCore packages - an RFC 9727 API catalog at /.well-known/api-catalog (Bielu.AspNetCore.ApiCatalog), a read-only CNCF xRegistry of its AsyncAPI messages and schemas (Bielu.AspNetCore.XRegistry), and an experimental Model Context Protocol server that lets AI agents look up its operations and message contracts (Bielu.AspNetCore.ApiDescriptions.Mcp). Use when clients, gateways, schema registries, or AI agents need to find or read the OpenAPI, AsyncAPI, Arazzo, or OpenRPC documents an app serves.
---

# API discovery

Three packages publish what an app's API descriptions contain, each for a different consumer. They read the documents the way build-time generation writes them, so overlays and serialized-document transformers are already applied: whatever a public overlay removes is removed from these too.

| Consumer | Package | Endpoint |
| --- | --- | --- |
| Clients, gateways, crawlers that need the documents' URLs | `Bielu.AspNetCore.ApiCatalog` | `/.well-known/api-catalog` |
| Schema-registry and CloudEvents tooling | `Bielu.AspNetCore.XRegistry` | `/registry`, `/.well-known/xregistry` |
| AI agents building an integration | `Bielu.AspNetCore.ApiDescriptions.Mcp` (experimental) | an MCP endpoint such as `/mcp` |

Documentation: <https://apidescriptions.bielu.pl/articles/api-catalog/overview.html>, `xregistry.html`, `mcp.html`. Source and issues: <https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions>.

All three expose what the documents contain, but they choose documents differently. That matters when an app registers both a public and an internal document, and an overlay only redacts the public one:

| Package | Which documents |
| --- | --- |
| API catalog | The documents the app serves at mapped routes (`MapAsyncApi`, `MapOpenApi`, `MapArazzo`, ...) |
| xRegistry | Every AsyncAPI document, unless narrowed: `options.IncludeDocuments("public")` |
| MCP server | Every registered document (all OpenAPI documents and every AsyncAPI, Arazzo and OpenRPC document), whatever routes the app maps. It has no per-document filter. |

So redacting the public document does not hide the internal one from the MCP server, or from an xRegistry without `IncludeDocuments`. When an app has an internal document, protect these endpoints (`RequireAuthorization(...)` on each convention builder). Alternatively, run the discovery endpoints from an app or environment that registers only the public documents.

## API catalog

```bash
dotnet add package Bielu.AspNetCore.ApiCatalog
```

```csharp
builder.Services.AddApiCatalog(options => options       // optional
    .AddServiceDoc("/scalar", "API reference")           // human-readable docs, rel service-doc
    .AddItem("https://payments.example.com/.well-known/api-catalog", "Payments")); // another API or catalog

var app = builder.Build();
app.MapOpenApi();
app.MapAsyncApi();
app.MapArazzo();
app.MapApiCatalog();
```

- The catalog is an RFC 9264 Linkset (`application/linkset+json; profile="https://www.rfc-editor.org/info/rfc9727"`), with one `service-desc` link per document the app serves. `GET` and `HEAD` both carry `Link: <…/.well-known/api-catalog>; rel="api-catalog"`.
- Documents are found from the app's endpoints: `MapAsyncApi()`, `MapArazzo()`, and `MapOpenRpc()` mark theirs. `MapOpenApi()` does not, so it is recognized by its route: if you changed it from `/openapi/{documentName}.json`, set `ApiCatalogOptions.OpenApiRoutePattern` to the same route, or `null` to leave OpenAPI out.
- An endpoint of your own is listed when it carries `ApiDescriptionDocumentMetadata(kind, mediaType)`; the kind must match the `IBuildTimeDocumentSource` that owns the documents.
- An API served from an endpoint rather than a document, such as the MCP server, is listed with `.WithApiCatalogItem("title")` on that endpoint. Routes with parameters cannot be linked and are left out.
- Links are absolute, built from the request. Behind a reverse proxy, call `app.UseForwardedHeaders()` before the catalog endpoint.
- `ApiUrl` (default `/`) is where the app's API lives; set it when the root serves nothing.

## xRegistry

```bash
dotnet add package Bielu.AspNetCore.XRegistry
```

```csharp
builder.Services.AddAsyncApi("orders");
builder.Services.AddXRegistry(options => options.WithRegistry("orders", "Orders registry")); // optional

var app = builder.Build();
app.MapAsyncApi();
app.MapXRegistry(); // /registry and /.well-known/xregistry
```

- Each AsyncAPI document becomes a message group and a schema group with the document's name. Each message under `components/messages` becomes a message definition, and its payload a schema it points at.
- Schemas keep their format: JSON Schema as a standalone `JsonSchema/draft-07` document, Avro as `Avro/X`, Protobuf as `Protobuf/X`. Combine with the Avro or Protobuf payload packages to serve those formats.
- Only messages under `components/messages` are listed; messages written inline in channels are not.
- Options: `WithRegistry(id, name)`, `Description`, `IncludeDocuments("v1", ...)`, and `MapXRegistry(prefix, mapWellKnownDiscovery)`.
- It is read-only and generated: every entity has `epoch` 1 and one version, `1`. Pagination, `filter`, `sort`, the document view (`/export`, `?doc`), and the `endpoints` group are not implemented; `?inline` is.

## MCP server (experimental)

```bash
dotnet add package Bielu.AspNetCore.ApiDescriptions.Mcp
dotnet add package ModelContextProtocol.AspNetCore   # HTTP transport
```

```csharp
#pragma warning disable BIELUMCP001 // experimental
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithApiDescriptions();
#pragma warning restore BIELUMCP001

var app = builder.Build();
app.MapMcp("/mcp").WithApiCatalogItem("MCP server"); // optional: list it in the API catalog
app.MapApiCatalog();
```

Read-only tools (`readOnlyHint`); they never call the app's APIs:

| Tool | Returns |
| --- | --- |
| `list_api_descriptions` | every document with its kind, name, resource URI, and which tools can inspect it |
| `find_api_operations` | best-matching operations for a query, with handles; filters `kind`, `document`, `action`, `protocol`; paged |
| `get_api_operation` | one operation's documented contract: channel, servers, security, messages with payload and header schemas, referenced parts, and what the document does not specify |
| `get_api_description` | a whole document as JSON |
| `list_asyncapi_operations`, `get_asyncapi_message` | AsyncAPI operations of a document, and one message with its references |

- Each document is also the resource `apidescription://{kind}/{name}`.
- Search and per-operation inspection cover AsyncAPI documents only so far; other kinds are available whole.
- `action` is relative to the documented app: `send` means the app sends, so a client receives.
- It reports `BIELUMCP001`; tool names and outputs may change in a minor release. Suppress the diagnostic only where it is registered, and tell the user it is experimental.
- It works with any MCP transport and next to your own tools.

## Verify

- `GET /.well-known/api-catalog` lists every document with an absolute URL that resolves from the client's side (check behind the proxy).
- `GET /registry?inline` shows the expected message and schema groups; `GET /registry/schemagroups/<doc>/schemas/<message>` returns the schema document.
- An MCP client lists the tools, and `find_api_operations` finds a known operation.

## Troubleshooting

- The catalog lacks OpenAPI documents: `MapOpenApi()` uses a custom route; set `OpenApiRoutePattern`.
- Catalog links point at `http://` or an internal host behind a proxy: add `UseForwardedHeaders()` before the endpoint.
- The catalog lacks the MCP server: the MCP endpoint is not marked with `WithApiCatalogItem()`.
- A message is missing from the registry: it is not under `components/messages`, for example because a transformer or overlay wrote it inline in a channel.
