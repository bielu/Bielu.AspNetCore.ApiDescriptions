<p align="center">
  <img src="docs/images/logo.svg" alt="Bielu API Descriptions logo" width="160">
</p>

<h1 align="center">Bielu API Descriptions</h1>

<p align="center">
  AsyncAPI, Arazzo, Overlay and friends for ASP.NET Core: generate, validate, transform and browse the descriptions of
  your request/response and event-driven APIs.
</p>

<p align="center">
  <a href="https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/actions/workflows/buildAndPublishPackage.yml"><img src="https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/actions/workflows/buildAndPublishPackage.yml/badge.svg" alt="CI"></a>
  <a href="https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi/"><img src="https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi?logo=nuget&label=nuget" alt="NuGet"></a>
  <a href="https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi/"><img src="https://img.shields.io/nuget/dt/Bielu.AspNetCore.AsyncApi?logo=nuget&label=downloads" alt="NuGet downloads"></a>
  <a href="https://www.npmjs.com/package/@bielu/scalar-arazzo"><img src="https://img.shields.io/npm/v/@bielu/scalar-arazzo?logo=npm&label=%40bielu%2Fscalar-arazzo" alt="npm @bielu/scalar-arazzo"></a>
  <a href="https://apidescriptions.bielu.pl/"><img src="https://img.shields.io/badge/docs-apidescriptions.bielu.pl-blue" alt="Documentation"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-yellow.svg" alt="License: MIT"></a>
</p>

<p align="center">
  <a href="https://apidescriptions.bielu.pl/articles/getting-started.html"><b>Getting started</b></a> ·
  <a href="https://apidescriptions.bielu.pl/"><b>Documentation</b></a> ·
  <a href="#packages"><b>Packages</b></a> ·
  <a href="#examples"><b>Examples</b></a> ·
  <a href="CHANGELOG.md"><b>Changelog</b></a>
</p>

---

The flagship package, [`Bielu.AspNetCore.AsyncApi`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi/),
generates [AsyncAPI](https://www.asyncapi.com/) documents from minimal or controller-based APIs, with the same
developer experience as [`Microsoft.AspNetCore.OpenApi`](https://www.nuget.org/packages/Microsoft.AspNetCore.OpenApi).
Around it, the repository ships libraries, CLI tools and [Scalar](https://scalar.com/) plugins for
[Arazzo](https://spec.openapis.org/arazzo/latest.html) workflows, [Overlay](https://spec.openapis.org/overlay/latest.html)
transformations, an [RFC 9727](https://www.rfc-editor.org/rfc/rfc9727) API catalog, [CloudEvents](https://cloudevents.io/),
[LikeC4](https://likec4.dev/) architecture models and more.

The repository is .NET-first, but the Scalar plugins are also published on npm as `@bielu/scalar-*`, so a static
page or a JavaScript app can use them with no ASP.NET Core app behind it (see [Scalar plugins](#scalar-plugins)).

![An Arazzo workflow in the Scalar API Reference, next to the OpenAPI and AsyncAPI documents its steps call](docs/images/arazzo/scalar-workflow-overview.jpg)

## At a glance

| I want to… | Use |
| --- | --- |
| Generate an AsyncAPI document from my ASP.NET Core app | [`Bielu.AspNetCore.AsyncApi`](#asyncapi) and its attributes, at runtime or on `dotnet build` |
| Describe payloads as Avro, Protobuf, OpenAPI schemas or CloudEvents | The [payload format packages](#asyncapi) |
| Document workflows that span HTTP calls and messages | [`Bielu.AspNetCore.Arazzo`](#arazzo-overlay-and-discovery), validated against the app's own documents |
| Patch generated documents without touching code | [`Bielu.AspNetCore.AsyncApi.Overlay`](#asyncapi) or the framework-free [`Bielu.Overlay.NET`](#arazzo-overlay-and-discovery) |
| Browse and try it all in one UI | The [Scalar plugins](#scalar-plugins): SignalR, gRPC and broker consoles, Arazzo and LikeC4 views, OpenRPC methods with a JSON-RPC console |
| Let clients, registries and AI agents find my APIs | The [API catalog](#arazzo-overlay-and-discovery), [xRegistry](#asyncapi) and the [MCP server](#tooling) |
| Validate, diff and merge documents in CI | The [CLI tools](#tooling) |

## Quick start

**1. Install**

```bash
dotnet add package Bielu.AspNetCore.AsyncApi
dotnet add package Bielu.AspNetCore.AsyncApi.Attributes
dotnet add package Scalar.AspNetCore   # optional: interactive documentation UI
```

Prefer a ready-made project? Run `dotnet new install Bielu.AspNetCore.AsyncApi.Templates`, then
`dotnet new asyncapi-webapi` (see [Templates](https://apidescriptions.bielu.pl/articles/templates.html)).

**2. Register the services and map the document**

```csharp
using Bielu.AspNetCore.AsyncApi.Extensions;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAsyncApi(options =>
{
    options.AddServer("mosquitto", "test.mosquitto.org", "mqtt");
    options.WithInfo("Streetlights API", "1.0.0");
});

var app = builder.Build();

app.MapAsyncApi(); // GET /asyncapi/v1.json
app.MapScalarApiReference(options =>
{
    options.AddAsyncApiDocument("v1", "Streetlights API", "/asyncapi/v1.json");
});

app.Run();
```

**3. Describe channels and operations**

```csharp
using Bielu.AspNetCore.AsyncApi.Attributes;

[AsyncApi]
public class StreetlightMessageBus
{
    [Channel("light/measured", Servers = new[] { "mosquitto" })]
    [SendOperation(typeof(LightMeasuredEvent), "Light", Summary = "Publishes a light measurement.")]
    public void PublishLightMeasurement(LightMeasuredEvent lightMeasuredEvent) { }
}
```

Run the app and open `/asyncapi/v1.json` for the document or `/scalar` for the UI. The
[Getting Started](https://apidescriptions.bielu.pl/articles/getting-started.html) guide walks through this in more detail.

## Features

**Generation**

- Runtime and build-time generation: serve documents from the app, or write them on `dotnet build` with
  `dotnet getdocument`, alongside the app's OpenAPI and Arazzo documents
- Document, operation and schema transformers, with XML documentation comments as descriptions
- Multiple documents per app, and a document per API version through `Asp.Versioning`
- Native AOT through a source-generated metadata provider, verified in CI
- Roslyn analyzers for attribute usage and service registration order
- Wolverine integration that documents channels and operations from Wolverine's message routing

**Protocols and payloads**

- Bindings for AMQP, Anypoint MQ, Google Pub/Sub, HTTP, IBM MQ, JMS, Kafka, MQTT, MQTT 5, NATS, Pulsar, ROS 2, SNS,
  Solace, SQS and WebSockets, plus SignalR, gRPC, SSE and WebRTC
- Payloads as JSON Schema, Apache Avro, OpenAPI 3.0 Schema Objects or `.proto` sources
- CloudEvents 1.0 messages: binary-mode headers per protocol binding, or the structured envelope
- [C# 15 union types](https://apidescriptions.bielu.pl/articles/union-types.html) as message payloads on .NET 11

**Workflows, transformations and discovery**

- Arazzo workflows that reference the app's own AsyncAPI and OpenAPI documents, validated at startup
- Overlays applied in the generation pipeline, so the served and build-time documents are already transformed
- An RFC 9727 API catalog at `/.well-known/api-catalog`, listing every AsyncAPI, OpenAPI and Arazzo document the app
  serves
- A read-only CNCF xRegistry of the app's messages and payload schemas
- An MCP server (experimental) that lets AI agents find the app's operations and read their complete contracts
- Document merging for API gateways, in code or from the CLI

**Visualization**

- Scalar consoles that invoke SignalR hubs and gRPC methods, and publish to or tail Kafka channels through an opt-in
  server-side bridge
- Arazzo workflows in Scalar: flowcharts, sequence diagrams and the data flow between steps, linked to the operations
  they call
- LikeC4 architecture models generated from the AsyncAPI documents and drawn in Scalar, with a check that a
  hand-drawn model still matches the documents
- OpenRPC documents in Scalar: each JSON-RPC method, its components, and a console that calls it over a WebSocket or
  HTTP

**Tooling**

- CLI tools to generate, merge, validate, diff and diagram AsyncAPI documents, to validate, lint and diff Arazzo
  documents, and to apply Overlays
- `dotnet new` templates for Web API, SignalR, gRPC, worker and multi-project solutions
- A migration path from Saunter

## Supported specifications

| Specification | Versions | Produced by |
| --- | --- | --- |
| AsyncAPI | 3.1.0 (default), 2.6.0 | `Bielu.AspNetCore.AsyncApi`; read by the CLI and `Bielu.AspNetCore.AsyncApi.Merger` |
| Arazzo | 1.0.x, 1.1.x (1.1.0 by default) | `Bielu.AspNetCore.Arazzo`; read by `Bielu.Arazzo.NET.Readers` and `Bielu.Arazzo.Cli` |
| Overlay | 1.0.x, 1.1.x | applied by `Bielu.Overlay.NET`; read by `Bielu.Overlay.NET.Readers` and `Bielu.Overlay.Cli` |
| OpenRPC | 1.0.x to 1.4.x (1.4.0 generated) | `Bielu.AspNetCore.OpenRpc`; read by `Bielu.OpenRpc.NET.Readers` |
| API Catalog | RFC 9727, as an RFC 9264 Linkset | `Bielu.AspNetCore.ApiCatalog` |
| CloudEvents | 1.0 (binary and structured mode) | `Bielu.AspNetCore.AsyncApi.CloudEvents`, as AsyncAPI message headers or payload |
| Apache Avro | 1.9.0 declared (`schemaFormat`), configurable | `Bielu.AspNetCore.AsyncApi.Avro`, as AsyncAPI message payloads |
| OpenAPI Schema Object | 3.0.0 (`schemaFormat`) | `Bielu.AspNetCore.AsyncApi.OpenApiSchema`, as AsyncAPI message payloads |
| Protocol Buffers | proto2, proto3; editions files keep their JSON Schema | `Bielu.AspNetCore.AsyncApi.Protobuf`, as `.proto` payload sources |
| LikeC4 | 1.x DSL (checked against LikeC4 1.61) | `Bielu.AspNetCore.AsyncApi.LikeC4`, from the AsyncAPI documents |
| xRegistry | 1.0-rc4 (message and schema registries; read-only) | `Bielu.AspNetCore.XRegistry`, from the AsyncAPI documents |
| Model Context Protocol | as negotiated by the `ModelContextProtocol` C# SDK 2.3 | `Bielu.AspNetCore.ApiDescriptions.Mcp` (experimental) |

Every runtime package targets **.NET 10** and **.NET 11**. See
[Supported specifications](https://apidescriptions.bielu.pl/articles/supported-specifications.html) and
[Supported .NET versions](https://apidescriptions.bielu.pl/articles/supported-dotnet-versions.html) for the details
and the support policy.

## Packages

All NuGet packages share one version, so their badges move together.

### AsyncAPI

| Package | Version | Description |
| --- | --- | --- |
| [`Bielu.AspNetCore.AsyncApi`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi/) | Core library: `AddAsyncApi`/`MapAsyncApi`, schema generation, transformers, Native AOT source generator |
| [`Bielu.AspNetCore.AsyncApi.Attributes`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Attributes/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Attributes?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Attributes/) | Attributes for declaring channels, operations and messages, with the AsyncAPI analyzers |
| [`Bielu.AspNetCore.AsyncApi.Versioning`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Versioning/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Versioning?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Versioning/) | `Asp.Versioning` integration (`AddAsyncApiForApiVersions`) |
| [`Bielu.AspNetCore.AsyncApi.Wolverine`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Wolverine/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Wolverine?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Wolverine/) | Builds channels and operations from Wolverine's message routing |
| [`Bielu.AspNetCore.AsyncApi.CloudEvents`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.CloudEvents/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.CloudEvents?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.CloudEvents/) | Describes messages as CloudEvents 1.0 events |
| [`Bielu.AspNetCore.AsyncApi.Avro`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Avro/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Avro?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Avro/) | `AddAvroPayloads()`: message payloads as Apache Avro schemas |
| [`Bielu.AspNetCore.AsyncApi.OpenApiSchema`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.OpenApiSchema/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.OpenApiSchema?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.OpenApiSchema/) | `AddOpenApiSchemaPayloads()`: message payloads as OpenAPI 3.0 Schema Objects |
| [`Bielu.AspNetCore.AsyncApi.Protobuf`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Protobuf/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Protobuf?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Protobuf/) | `AddProtobufPayloads()`: Protocol Buffers payloads by their `.proto` source |
| [`Bielu.AspNetCore.AsyncApi.LikeC4`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.LikeC4/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.LikeC4?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.LikeC4/) | Generates a LikeC4 architecture model (`.c4`) from AsyncAPI documents |
| [`Bielu.AspNetCore.XRegistry`](https://www.nuget.org/packages/Bielu.AspNetCore.XRegistry/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.XRegistry?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.XRegistry/) | Serves the messages and payload schemas as a read-only CNCF xRegistry (`MapXRegistry`) |
| [`Bielu.AspNetCore.AsyncApi.Overlay`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Overlay/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Overlay?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Overlay/) | `AddOverlay(...)` for AsyncAPI documents |
| [`Bielu.AspNetCore.AsyncApi.Merger`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Merger/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Merger?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Merger/) | Merges several AsyncAPI documents, for example behind a gateway |
| [`Bielu.AspNetCore.AsyncApi.Extensions.Protocols.SignalR`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.SignalR/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.SignalR?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.SignalR/) | SignalR bindings |
| [`Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Grpc`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Grpc/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Grpc?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Grpc/) | gRPC bindings |
| [`Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Sse`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Sse/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Sse?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Sse/) | Server-Sent Events bindings |
| [`Bielu.AspNetCore.AsyncApi.Extensions.Protocols.WebRtc`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.WebRtc/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.WebRtc?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Extensions.Protocols.WebRtc/) | WebRTC bindings |

### Arazzo, Overlay and discovery

| Package | Version | Description |
| --- | --- | --- |
| [`Bielu.Arazzo.NET`](https://www.nuget.org/packages/Bielu.Arazzo.NET/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.Arazzo.NET?label=)](https://www.nuget.org/packages/Bielu.Arazzo.NET/) | Framework-free Arazzo object model, writers, validation and runtime expressions |
| [`Bielu.Arazzo.NET.Readers`](https://www.nuget.org/packages/Bielu.Arazzo.NET.Readers/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.Arazzo.NET.Readers?label=)](https://www.nuget.org/packages/Bielu.Arazzo.NET.Readers/) | JSON and YAML readers for Arazzo documents |
| [`Bielu.AspNetCore.Arazzo`](https://www.nuget.org/packages/Bielu.AspNetCore.Arazzo/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.Arazzo?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.Arazzo/) | `AddArazzo`/`MapArazzo`, fluent workflow builder, startup validation against the app's own documents |
| [`Bielu.AspNetCore.Arazzo.Overlay`](https://www.nuget.org/packages/Bielu.AspNetCore.Arazzo.Overlay/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.Arazzo.Overlay?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.Arazzo.Overlay/) | `AddOverlay(...)` for Arazzo documents |
| [`Bielu.AspNetCore.Overlay`](https://www.nuget.org/packages/Bielu.AspNetCore.Overlay/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.Overlay?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.Overlay/) | The spec-neutral overlay pipeline the overlay integrations share |
| [`Bielu.Overlay.NET`](https://www.nuget.org/packages/Bielu.Overlay.NET/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.Overlay.NET?label=)](https://www.nuget.org/packages/Bielu.Overlay.NET/) | Framework-free Overlay 1.0/1.1 object model, validator and apply engine for any JSON/YAML description |
| [`Bielu.Overlay.NET.Readers`](https://www.nuget.org/packages/Bielu.Overlay.NET.Readers/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.Overlay.NET.Readers?label=)](https://www.nuget.org/packages/Bielu.Overlay.NET.Readers/) | JSON and YAML readers for Overlay documents |
| [`Bielu.OpenRpc.NET`](https://www.nuget.org/packages/Bielu.OpenRpc.NET/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.OpenRpc.NET?label=)](https://www.nuget.org/packages/Bielu.OpenRpc.NET/) | Framework-free OpenRPC 1.x object model, writers and validator for JSON-RPC 2.0 API descriptions |
| [`Bielu.OpenRpc.NET.Readers`](https://www.nuget.org/packages/Bielu.OpenRpc.NET.Readers/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.OpenRpc.NET.Readers?label=)](https://www.nuget.org/packages/Bielu.OpenRpc.NET.Readers/) | JSON and YAML readers for OpenRPC documents |
| [`Bielu.AspNetCore.OpenRpc`](https://www.nuget.org/packages/Bielu.AspNetCore.OpenRpc/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.OpenRpc?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.OpenRpc/) | `AddOpenRpc`/`MapOpenRpc`: OpenRPC documents generated from JSON-RPC target classes, build-time generation, `rpc.discover` |
| [`Bielu.AspNetCore.OpenRpc.StreamJsonRpc`](https://www.nuget.org/packages/Bielu.AspNetCore.OpenRpc.StreamJsonRpc/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.OpenRpc.StreamJsonRpc?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.OpenRpc.StreamJsonRpc/) | Describes StreamJsonRpc targets by StreamJsonRpc's own rules, and adds `rpc.discover` to a connection |
| [`Bielu.AspNetCore.ApiCatalog`](https://www.nuget.org/packages/Bielu.AspNetCore.ApiCatalog/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.ApiCatalog?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.ApiCatalog/) | RFC 9727 API catalog endpoint (`MapApiCatalog`) |

### Scalar plugins

The .NET packages serve the plugin bundles from the app. Each `.Aspire` companion adds the same plugin to a .NET Aspire
AppHost's Scalar resource.

| Package | Version | Description |
| --- | --- | --- |
| [`Bielu.AspNetCore.AsyncApi.Scalar`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Scalar/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Scalar?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Scalar/) | Shared infrastructure for the Scalar console plugins |
| [`Bielu.AspNetCore.AsyncApi.Scalar.SignalR`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Scalar.SignalR/) (+ `.Aspire`) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Scalar.SignalR?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Scalar.SignalR/) | Interactive SignalR console |
| [`Bielu.AspNetCore.AsyncApi.Scalar.Grpc`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Scalar.Grpc/) (+ `.Aspire`) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Scalar.Grpc?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Scalar.Grpc/) | Interactive gRPC-Web console |
| [`Bielu.AspNetCore.AsyncApi.Scalar.Broker`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Scalar.Broker/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Scalar.Broker?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Scalar.Broker/) | Broker console with an opt-in server-side publish/tail bridge |
| [`Bielu.AspNetCore.AsyncApi.Scalar.Broker.Kafka`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Scalar.Broker.Kafka/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Scalar.Broker.Kafka?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Scalar.Broker.Kafka/) | Kafka driver for the broker console |
| [`Bielu.AspNetCore.Arazzo.Scalar`](https://www.nuget.org/packages/Bielu.AspNetCore.Arazzo.Scalar/) (+ `.Aspire`) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.Arazzo.Scalar?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.Arazzo.Scalar/) | Arazzo workflows in the Scalar API Reference, next to the OpenAPI/AsyncAPI documents their steps call |
| [`Bielu.AspNetCore.Arazzo.Scalar.Runner`](https://www.nuget.org/packages/Bielu.AspNetCore.Arazzo.Scalar.Runner/) (+ `.Aspire`) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.Arazzo.Scalar.Runner?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.Arazzo.Scalar.Runner/) | Runs those Arazzo workflows from the page, over HTTP and Kafka, with live progress |
| [`Bielu.AspNetCore.LikeC4.Scalar`](https://www.nuget.org/packages/Bielu.AspNetCore.LikeC4.Scalar/) (+ `.Aspire`) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.LikeC4.Scalar?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.LikeC4.Scalar/) | The views of a LikeC4 model (`likec4 export json`) in the Scalar API Reference |
| [`Bielu.AspNetCore.OpenRpc.Scalar`](https://www.nuget.org/packages/Bielu.AspNetCore.OpenRpc.Scalar/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.OpenRpc.Scalar?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.OpenRpc.Scalar/) | OpenRPC documents in the Scalar API Reference, with a Try it console per JSON-RPC method |

The plugins are on npm too, for a JavaScript app or a static page with no ASP.NET Core app behind it
(see [NPM packages](https://apidescriptions.bielu.pl/articles/npm/overview.html)):

| npm package | Version | Downloads | Adds to Scalar |
| --- | --- | --- | --- |
| [`@bielu/scalar-arazzo`](https://www.npmjs.com/package/@bielu/scalar-arazzo) | [![npm](https://img.shields.io/npm/v/@bielu/scalar-arazzo?label=)](https://www.npmjs.com/package/@bielu/scalar-arazzo) | [![npm downloads](https://img.shields.io/npm/dm/@bielu/scalar-arazzo?label=)](https://www.npmjs.com/package/@bielu/scalar-arazzo) | An Arazzo document type: workflows, flowcharts and links from each step to the operation it calls |
| [`@bielu/scalar-arazzo-runner`](https://www.npmjs.com/package/@bielu/scalar-arazzo-runner) | [![npm](https://img.shields.io/npm/v/@bielu/scalar-arazzo-runner?label=)](https://www.npmjs.com/package/@bielu/scalar-arazzo-runner) | [![npm downloads](https://img.shields.io/npm/dm/@bielu/scalar-arazzo-runner?label=)](https://www.npmjs.com/package/@bielu/scalar-arazzo-runner) | A **Run** button with live progress for the workflows `@bielu/scalar-arazzo` shows |
| [`@bielu/scalar-likec4`](https://www.npmjs.com/package/@bielu/scalar-likec4) | [![npm](https://img.shields.io/npm/v/@bielu/scalar-likec4?label=)](https://www.npmjs.com/package/@bielu/scalar-likec4) | [![npm downloads](https://img.shields.io/npm/dm/@bielu/scalar-likec4?label=)](https://www.npmjs.com/package/@bielu/scalar-likec4) | A LikeC4 document type: the views of an architecture model, dynamic views as sequence diagrams |
| [`@bielu/scalar-signalr`](https://www.npmjs.com/package/@bielu/scalar-signalr) | [![npm](https://img.shields.io/npm/v/@bielu/scalar-signalr?label=)](https://www.npmjs.com/package/@bielu/scalar-signalr) | [![npm downloads](https://img.shields.io/npm/dm/@bielu/scalar-signalr?label=)](https://www.npmjs.com/package/@bielu/scalar-signalr) | A live SignalR console: connect to hubs, invoke methods, watch server events |
| [`@bielu/scalar-grpc`](https://www.npmjs.com/package/@bielu/scalar-grpc) | [![npm](https://img.shields.io/npm/v/@bielu/scalar-grpc?label=)](https://www.npmjs.com/package/@bielu/scalar-grpc) | [![npm downloads](https://img.shields.io/npm/dm/@bielu/scalar-grpc?label=)](https://www.npmjs.com/package/@bielu/scalar-grpc) | A live gRPC-Web console for unary and server-streaming methods |
| [`@bielu/scalar-broker`](https://www.npmjs.com/package/@bielu/scalar-broker) | [![npm](https://img.shields.io/npm/v/@bielu/scalar-broker?label=)](https://www.npmjs.com/package/@bielu/scalar-broker) | [![npm downloads](https://img.shields.io/npm/dm/@bielu/scalar-broker?label=)](https://www.npmjs.com/package/@bielu/scalar-broker) | A Kafka/MQTT/AMQP console; needs the bridge `Bielu.AspNetCore.AsyncApi.Scalar.Broker` mounts |
| [`@bielu/scalar-openrpc`](https://www.npmjs.com/package/@bielu/scalar-openrpc) | [![npm](https://img.shields.io/npm/v/@bielu/scalar-openrpc?label=)](https://www.npmjs.com/package/@bielu/scalar-openrpc) | [![npm downloads](https://img.shields.io/npm/dm/@bielu/scalar-openrpc?label=)](https://www.npmjs.com/package/@bielu/scalar-openrpc) | An OpenRPC document type: JSON-RPC methods and components, with a console that calls them |

### Tooling

| Package | Version | Description |
| --- | --- | --- |
| [`Bielu.AspNetCore.AsyncApi.Cli`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Cli/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Cli?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Cli/) | `dotnet asyncapi`: `getdocument`, `merge`, `validate`, `diff` |
| [`Bielu.Arazzo.Cli`](https://www.nuget.org/packages/Bielu.Arazzo.Cli/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.Arazzo.Cli?label=)](https://www.nuget.org/packages/Bielu.Arazzo.Cli/) | `dotnet arazzo`: validate, lint and diff Arazzo documents |
| [`Bielu.OpenRpc.Cli`](https://www.nuget.org/packages/Bielu.OpenRpc.Cli/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.OpenRpc.Cli?label=)](https://www.nuget.org/packages/Bielu.OpenRpc.Cli/) | `dotnet openrpc`: validate, diff and convert OpenRPC documents |
| [`Bielu.Overlay.Cli`](https://www.nuget.org/packages/Bielu.Overlay.Cli/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.Overlay.Cli?label=)](https://www.nuget.org/packages/Bielu.Overlay.Cli/) | `dotnet overlay`: apply and validate overlays |
| [`Bielu.AspNetCore.AsyncApi.Templates`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Templates/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.Templates?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Templates/) | `dotnet new` templates: `asyncapi-webapi`, `-signalr`, `-grpc`, `-console`, `-sln` |
| [`Bielu.AspNetCore.AsyncApi.ApiDescription.Server`](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.ApiDescription.Server/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.AsyncApi.ApiDescription.Server?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.ApiDescription.Server/) | MSBuild targets that run `dotnet asyncapi` after each build |
| [`Bielu.AspNetCore.ApiDescriptions`](https://www.nuget.org/packages/Bielu.AspNetCore.ApiDescriptions/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.ApiDescriptions?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.ApiDescriptions/) | Build-time generation shared by every document family; comes in with `Bielu.AspNetCore.AsyncApi` and `Bielu.AspNetCore.ApiCatalog` |
| [`Bielu.AspNetCore.ApiDescriptions.Mcp`](https://www.nuget.org/packages/Bielu.AspNetCore.ApiDescriptions.Mcp/) | [![NuGet](https://img.shields.io/nuget/v/Bielu.AspNetCore.ApiDescriptions.Mcp?label=)](https://www.nuget.org/packages/Bielu.AspNetCore.ApiDescriptions.Mcp/) | Experimental: the app's API descriptions as Model Context Protocol tools and resources (`WithApiDescriptions`) |

`Bielu.Spec.Shared`, `Bielu.Cli.Shared` and `Bielu.AspNetCore.Scalar.Plugins.Shared` hold internals shared by the
packages above and are not meant to be referenced directly.

## Examples

The [`src/examples`](src/examples) folder has runnable samples:

| Example | Shows |
| --- | --- |
| [`StreetlightsAPI`](src/examples/StreetlightsAPI) | Minimal single-service app; the best starting point |
| [`SignalRChat`](src/examples/SignalRChat) | SignalR hub with the interactive Scalar console, and an Arazzo workflow that runs over the hub |
| [`GrpcGreeter`](src/examples/GrpcGreeter) | gRPC service with the interactive gRPC-Web console |
| [`ArazzoScalar`](src/examples/ArazzoScalar) | Arazzo workflows in Scalar, next to the OpenAPI and AsyncAPI documents their steps call |
| [`ArazzoRunner`](src/examples/ArazzoRunner) | Arazzo workflows run from Scalar with real HTTP calls and Kafka messages, signed in with SSO, and stopping to ask for a decision |
| [`JsonRpcCalculator`](src/examples/JsonRpcCalculator) | StreamJsonRpc server on a WebSocket, its OpenRPC document, and the document in Scalar with a Try it console |
| [`aspire`](src/examples/aspire) | .NET Aspire microservices behind a YARP gateway that merges their AsyncAPI documents |
| [`OverlayDemo`](src/examples/OverlayDemo) | Overlays applied to an AsyncAPI and an Arazzo document |
| [`AotStreetlights`](src/examples/AotStreetlights) | `PublishAot` with the source-generated metadata provider |
| [`BuildTimeDocuments`](src/examples/BuildTimeDocuments) | OpenAPI, AsyncAPI and Arazzo documents written by `dotnet getdocument` |

```bash
cd src/examples/StreetlightsAPI
dotnet run
# AsyncAPI JSON: http://localhost:5000/asyncapi/v1.json
# Scalar UI:     http://localhost:5000/scalar
```

## Skills for coding agents

The `api-descriptions` plugin teaches coding agents to use these packages. It works in Claude Code and Codex, and installs every skill at once:

Claude Code:

```text
/plugin marketplace add bielu/Bielu.AspNetCore.ApiDescriptions
/plugin install api-descriptions@bielu
```

Codex (then install `api-descriptions` from the plugin directory):

```bash
codex plugin marketplace add bielu/Bielu.AspNetCore.ApiDescriptions
```

See [Agent skills](https://apidescriptions.bielu.pl/articles/agent-skills.html) for other agents and what each skill covers.

## Documentation

The full documentation lives at **[apidescriptions.bielu.pl](https://apidescriptions.bielu.pl/)**. For coding agents and other tools that read Markdown, the site also serves [`llms.txt`](https://apidescriptions.bielu.pl/llms.txt), an index of the guides, and [`llms-full.txt`](https://apidescriptions.bielu.pl/llms-full.txt), all of them in one file; each guide's Markdown sits next to its page, at the same path ending in `.md`.

Good places to start:

| Topic | Articles |
| --- | --- |
| Basics | [Getting Started](https://apidescriptions.bielu.pl/articles/getting-started.html) · [Attributes](https://apidescriptions.bielu.pl/articles/attributes.html) · [Configuration](https://apidescriptions.bielu.pl/articles/configuration.html) · [Multiple documents](https://apidescriptions.bielu.pl/articles/multiple-documents.html) · [Templates](https://apidescriptions.bielu.pl/articles/templates.html) |
| Build and ship | [Build-time generation](https://apidescriptions.bielu.pl/articles/build-time-generation.html) · [Native AOT](https://apidescriptions.bielu.pl/articles/native-aot.html) · [CLI](https://apidescriptions.bielu.pl/articles/cli.html) · [Merger and API gateway](https://apidescriptions.bielu.pl/articles/merger-gateway.html) |
| Protocols | [Broker bindings](https://apidescriptions.bielu.pl/articles/protocols-broker-bindings.html) · [SignalR](https://apidescriptions.bielu.pl/articles/protocols-signalr.html) · [gRPC](https://apidescriptions.bielu.pl/articles/protocols-grpc.html) · [SSE](https://apidescriptions.bielu.pl/articles/protocols-sse.html) · [WebRTC](https://apidescriptions.bielu.pl/articles/protocols-webrtc.html) · [Wolverine](https://apidescriptions.bielu.pl/articles/wolverine.html) |
| Payloads | [CloudEvents](https://apidescriptions.bielu.pl/articles/cloudevents.html) · [Avro](https://apidescriptions.bielu.pl/articles/avro.html) · [OpenAPI schema](https://apidescriptions.bielu.pl/articles/openapi-schema.html) · [Protobuf](https://apidescriptions.bielu.pl/articles/protobuf.html) · [Union types](https://apidescriptions.bielu.pl/articles/union-types.html) |
| UI and visualization | [Scalar consoles](https://apidescriptions.bielu.pl/articles/scalar-consoles.html) · [Arazzo in Scalar](https://apidescriptions.bielu.pl/articles/arazzo/scalar.html) · [Running workflows](https://apidescriptions.bielu.pl/articles/arazzo/running-workflows.html) · [LikeC4 models](https://apidescriptions.bielu.pl/articles/likec4.html) · [LikeC4 in Scalar](https://apidescriptions.bielu.pl/articles/likec4-scalar.html) · [OpenRPC in Scalar](https://apidescriptions.bielu.pl/articles/scalar-openrpc.html) · [NPM packages](https://apidescriptions.bielu.pl/articles/npm/overview.html) |
| Arazzo, Overlay, discovery | [Arazzo](https://apidescriptions.bielu.pl/articles/arazzo/overview.html) · [Arazzo extensions](https://apidescriptions.bielu.pl/articles/arazzo/extensions.html) · [Arazzo CLI](https://apidescriptions.bielu.pl/articles/arazzo/cli.html) · [Overlay](https://apidescriptions.bielu.pl/articles/overlay/overview.html) · [Overlays in the pipeline](https://apidescriptions.bielu.pl/articles/overlay/pipeline-integration.html) · [Overlay CLI](https://apidescriptions.bielu.pl/articles/overlay/cli.html) · [API catalog](https://apidescriptions.bielu.pl/articles/api-catalog/overview.html) · [xRegistry](https://apidescriptions.bielu.pl/articles/xregistry.html) · [MCP server](https://apidescriptions.bielu.pl/articles/mcp.html) |
| Upgrading | [Migrating to 3.0](https://apidescriptions.bielu.pl/articles/migration-to-3.0.html) · [Migrating to 2.0](https://apidescriptions.bielu.pl/articles/migration-to-2.0.html) · [Migrating from Saunter](https://apidescriptions.bielu.pl/articles/migration-from-saunter.html) |

The [changelog](CHANGELOG.md) lists what changed in each release.

## Contributing

The repository needs the **.NET 11 SDK** (pinned in `global.json`) and the **.NET 10 runtime**; `mise install`
provisions both, plus Node.js for the Scalar plugins. The solution is `src/Bielu.AspNetCore.AsyncApi.slnx`.

```bash
dotnet build src/Bielu.AspNetCore.AsyncApi.slnx
dotnet test
```

See [CONTRIBUTING.md](CONTRIBUTING.md) before opening a pull request. Every pull request that changes a package needs
a [changeset](.changeset/README.md).

## License

Copyright (c) 2025 Arkadiusz Biel. Licensed under the [MIT License](LICENSE). Parts are derived from
[dotnet/aspnetcore](https://github.com/dotnet/aspnetcore), also MIT; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
