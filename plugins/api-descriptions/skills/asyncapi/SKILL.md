---
name: asyncapi
description: Generate, customize, validate, and publish AsyncAPI documents from ASP.NET Core with Bielu.AspNetCore.AsyncApi and its companion packages, for SignalR, gRPC, SSE, WebSocket, WebRTC, and message brokers (Kafka, MQTT, AMQP), including Avro, Protobuf, and CloudEvents payloads, Wolverine, API versioning, build-time generation, Native AOT, the dotnet asyncapi CLI, and the Scalar consoles (@bielu/scalar-signalr, -grpc, -broker). Use when a .NET application describes event-driven or real-time APIs, references a Bielu.AspNetCore.AsyncApi package, or needs an AsyncAPI document mocked or shown in Scalar. Use Scalar's own skills for generic Scalar configuration.
---

# AsyncAPI for ASP.NET Core

`Bielu.AspNetCore.AsyncApi` generates AsyncAPI documents from ASP.NET Core code, the way `Microsoft.AspNetCore.OpenApi` does for OpenAPI: at runtime from `MapAsyncApi()`, and at build time through `dotnet getdocument`. Companion packages add protocol bindings, payload formats, integrations, tooling, and Scalar consoles.

Documentation: <https://apidescriptions.bielu.pl>. Source and issues: <https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions>.

Inspect the application first: its target framework, existing `AddAsyncApi` or `AddOpenApi` calls, the transports it uses (hubs, gRPC services, broker clients, Wolverine), and who consumes the documents (Scalar, CI, a gateway). Extend what exists rather than adding a second registration.

## Choose packages

The packages target `net10.0` and `net11.0`. Add only what the application uses.

| Need | Package | Read |
| --- | --- | --- |
| Generate and serve documents | `Bielu.AspNetCore.AsyncApi` (brings the attributes and analyzers) | this file |
| SignalR, gRPC, SSE, WebRTC | `Bielu.AspNetCore.AsyncApi.Extensions.Protocols.SignalR`, `.Grpc`, `.Sse`, `.WebRtc` | [protocols](references/protocols.md) |
| Kafka, MQTT, AMQP, NATS and other brokers | `ByteBard.AsyncAPI.NET.Bindings` (not referenced by the core package) | [protocols](references/protocols.md) |
| Avro, Protobuf, or OpenAPI Schema payloads | `Bielu.AspNetCore.AsyncApi.Avro`, `.Protobuf`, `.OpenApiSchema` | [payloads](references/payloads.md) |
| CloudEvents messages | `Bielu.AspNetCore.AsyncApi.CloudEvents` | [payloads](references/payloads.md) |
| Several documents, filters, transformers | core package | [documents](references/documents.md) |
| One document per API version | `Bielu.AspNetCore.AsyncApi.Versioning` | [documents](references/documents.md) |
| Channels from Wolverine routing | `Bielu.AspNetCore.AsyncApi.Wolverine` | [documents](references/documents.md) |
| Overlays on the served document | `Bielu.AspNetCore.AsyncApi.Overlay` | [documents](references/documents.md) |
| Native AOT | core package with `AddAsyncApiGeneratedMetadata()` | [documents](references/documents.md) |
| Merge services' documents (gateway) | `Bielu.AspNetCore.AsyncApi.Merger` | [tooling](references/tooling.md) |
| CLI: getdocument, merge, validate, diff, likec4 | `Bielu.AspNetCore.AsyncApi.Cli` (`dotnet asyncapi`) | [tooling](references/tooling.md) |
| Project templates | `Bielu.AspNetCore.AsyncApi.Templates` | [tooling](references/tooling.md) |
| Show, exercise, or mock in Scalar | `Scalar.AspNetCore`, `Bielu.AspNetCore.AsyncApi.Scalar.*`, `@scalar/mock-server` | [scalar](references/scalar.md) |

Arazzo workflows, OpenRPC, Overlay documents, the API catalog, xRegistry, the MCP server, and LikeC4 models are outside this skill. Use the matching skill of this plugin when it is installed, or the documentation site.

## Generate the document

```bash
dotnet add package Bielu.AspNetCore.AsyncApi
```

```csharp
builder.Services.AddAsyncApi(options =>
{
    options.WithInfo("Orders API", "1.0.0");
    options.AddServer("broker", "localhost:9092", "kafka", pathName: null, server => { });
});

app.MapAsyncApi(); // GET /asyncapi/v1.json
```

Declare channels and operations with attributes:

```csharp
[AsyncApi]
public class OrderEvents
{
    [Channel("orders.created")] // a Kafka topic: letters, digits, '.', '_' and '-' only
    [SendOperation(typeof(OrderCreated), "OrderCreated", Summary = "Emitted when an order is placed.")]
    public Task Publish(OrderCreated message) => Task.CompletedTask; // your publishing code
}
```

Rules:

- **Direction is the application's point of view.** `[SendOperation]` (`action: send`) means this application sends the message; `[ReceiveOperation]` (`action: receive`) means it receives it. For a SignalR hub, methods clients invoke are `[ReceiveOperation]`, and methods on the client interface (`IChatClient`) are `[SendOperation]`. Ask about direction the code does not show instead of guessing. `[PublishOperation]` and `[SubscribeOperation]` were removed in 3.0.
- **Document names make routes.** `AddAsyncApi("events", ...)` serves `/asyncapi/events.json`; without a name the document is `v1`. `[AsyncApi("events")]` assigns a class to that document. Use the same name in every URL you configure.
- **Version.** Output declares AsyncAPI `3.1.0` (`AsyncApiVersion.AsyncApi3_0`, the default). `AsyncApiVersion.AsyncApi2_0` emits `2.6.0`; keep the default unless a consumer requires 2.x. Some features, such as operation `reply`, exist only in 3.x.
- **Descriptions** come from attribute `Summary` and `Description`, or from XML comments with `options.IncludeXmlComments(...)`.
- **Classes in other assemblies** are found by the default reflection scan when that assembly references `Bielu.AspNetCore.AsyncApi.Attributes` and the application references the assembly. The Native AOT source generator sees only the application's own compilation; see [documents](references/documents.md#native-aot).
- **Customize** through transformers rather than by editing the JSON afterwards; see [documents](references/documents.md).
- **Analyzers** report `BASYNC*` diagnostics at build time. Fix the cause rather than suppressing them.

## Generate at build time

For CI, source control, or tools that need the file without running the app:

```bash
dotnet add package Microsoft.Extensions.ApiDescription.Server
```

```xml
<PropertyGroup>
  <OpenApiGenerateDocuments>true</OpenApiGenerateDocuments>
  <OpenApiDocumentsDirectory>$(MSBuildProjectDirectory)</OpenApiDocumentsDirectory>
  <OpenApiGenerateDocumentsOnBuild>true</OpenApiGenerateDocumentsOnBuild>
</PropertyGroup>
```

- `dotnet getdocument` writes the `v1` document to `<Project>.json` and the others to `<Project>_<name>.json`. When the application also has an OpenAPI `v1`, the AsyncAPI one is written as `<Project>_asyncapi-v1.json`; set `options.BuildTimeDocumentName` to choose the name.
- With `Microsoft.AspNetCore.OpenApi`, call `AddOpenApi()` before `AddAsyncApi()`, in the same method. Otherwise the Microsoft tool can write only the OpenAPI document; `BASYNC010` warns about it.
- `dotnet asyncapi getdocument` does the same without MSBuild, but only for applications with a `CreateHostBuilder`-style entry point, not minimal `WebApplication` apps; see [tooling](references/tooling.md).

## Verify

1. Request the document URL and check that it returns AsyncAPI JSON, not an error page or a login redirect.
2. Validate it: `dotnet asyncapi validate --file <path> --strict`, or `npx @scalar/cli@<version> document validate <path>` with the version from `npm view @scalar/cli version`.
3. Check that each expected channel, operation, and message is present, with the direction the code implies.
4. For a change to an existing API, compare with `dotnet asyncapi diff --base old.json --head new.json --fail-on-breaking`.

## Troubleshooting

- `No AsyncApi document with the name 'v1' was found.`: the application registered named documents. Use `/asyncapi/<name>.json`.
- A channel or operation is missing: check `[AsyncApi]` on the class (with the right document name), `[Channel]`, an operation attribute, the assembly rule above, and any member or tag filters on the document.
- Build-time generation writes only the OpenAPI document: move `AddOpenApi()` before `AddAsyncApi()`.
- Bindings are missing: the key passed to `AddChannelBinding` or `AddOperationBinding` must match `BindingsRef` on the attribute.
- Native AOT output differs from the normal build: register `AddAsyncApiGeneratedMetadata()` and add the message types to a `JsonSerializerContext`.
