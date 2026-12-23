---
name: arazzo
description: Author, serve, validate, and render Arazzo workflow documents in .NET with Bielu.Arazzo.NET and Bielu.AspNetCore.Arazzo, including the fluent workflow builder, self-wired sourceDescriptions checked against the app's own OpenAPI and AsyncAPI documents at startup, BARAZZO analyzers, build-time generation, the dotnet arazzo CLI (validate, lint, diff, impact), and the Scalar Arazzo plugin (@bielu/scalar-arazzo). Use when a .NET application describes multi-step API workflows across HTTP operations and message channels, references a Bielu Arazzo package, or needs workflows kept in step with its APIs.
---

# Arazzo for .NET

The [Arazzo Specification](https://spec.openapis.org/arazzo/latest.html) describes multi-step workflows over APIs. Arazzo 1.1 added `asyncapi` source descriptions, so one workflow can call HTTP operations and send or receive messages. These packages build, serve, validate, and render Arazzo documents; they do not execute workflows.

Documentation: <https://apidescriptions.bielu.pl/articles/arazzo/overview.html>. Source and issues: <https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions>.

Every `Bielu.*` package in this repository shares one version, the AsyncAPI packages included, so keep them all on the same version. Check the installed version's API before copying an example.

## Choose packages

| Need | Package | Read |
| --- | --- | --- |
| Workflows of an ASP.NET Core app, served and checked against its own APIs | `Bielu.AspNetCore.Arazzo` (brings the analyzers) | this file |
| Read, validate, or write Arazzo documents outside ASP.NET Core | `Bielu.Arazzo.NET` (model, writers, validator), `Bielu.Arazzo.NET.Readers` (JSON and YAML readers) | [library](references/library.md) |
| Validate, lint, diff, or check the impact of API changes in CI | `Bielu.Arazzo.Cli` (`dotnet arazzo`) | [ci](references/ci.md) |
| Render workflows in Scalar | `Bielu.AspNetCore.Arazzo.Scalar`, `.Scalar.Aspire`, or the `@bielu/scalar-arazzo` npm package | [scalar](references/scalar.md) |
| Apply overlays to the served document | `Bielu.AspNetCore.Arazzo.Overlay` (`options.AddOverlay(...)`) | the overlay documentation |

The OpenAPI and AsyncAPI documents the workflows call come from `Microsoft.AspNetCore.OpenApi` and `Bielu.AspNetCore.AsyncApi`; use the `asyncapi` skill of this plugin for the AsyncAPI side.

## Author workflows in code

```bash
dotnet add package Bielu.AspNetCore.Arazzo
```

```csharp
using Bielu.Arazzo.Models;
using Bielu.AspNetCore.Arazzo.Extensions;

builder.Services.AddOpenApi("v1");   // before AddArazzo and AddAsyncApi, see build-time generation
builder.Services.AddAsyncApi("v1");

builder.Services.AddArazzo(options =>
{
    options.WithInfo("Order workflows", "1.0.0");
    options.AddOpenApiSource("api", "v1");      // self-wired: the app's own OpenAPI document "v1"
    options.AddAsyncApiSource("events", "v1");  // self-wired: the app's own AsyncAPI document "v1"

    options.AddWorkflow("placeOrder", wf => wf
        .Step("create", s => s
            .Operation("createOrder")
            .Output("orderId", "$response.body#/id"))
        .Step("announce", s => s
            .DependsOn("create")
            .Channel("events", "orderPlaced", ArazzoStepAction.Send))
        .Output("orderId", "$steps.create.outputs.orderId"));
});

var app = builder.Build();
app.MapOpenApi();
app.MapAsyncApi();
app.MapArazzo(); // GET /arazzo/v1.json
```

Rules:

- **Sources.** `AddOpenApiSource` and `AddAsyncApiSource` point at a document the same app registers (`AddOpenApi`, `AddAsyncApi`), by name. A document the app does not serve, such as another service's API, is added by URL with `AddSourceDescription`. To check steps against a document the app ships but does not serve, register an `IArazzoSourceDocumentProvider` and use `AddSelfWiredSource`.
- **Step targets.** Each step sets exactly one of `Operation(operationId)`, `OperationPath(...)`, `Channel(source, channel, action)`, or `Workflow(...)`. `ArazzoStepAction.Send` means the workflow sends the message, `.Receive` that it waits for one. That is the opposite side from the AsyncAPI document: a workflow step that sends to the app targets a channel the app marks `[ReceiveOperation]`. `WithCorrelationId` only applies to a receiving step.
- **Channel names.** `Channel` names the channel's key in the AsyncAPI document as generated. In AsyncAPI 3 that is the id with characters outside `[A-Za-z0-9._-]` removed: `[Channel("orders/{id}")]` is keyed `ordersid`. In AsyncAPI 2.x documents it is the address. A channel added at runtime (Wolverine routing, a document transformer) needs `dynamic: true` on the step so the analyzer skips it.
- **Ids.** Workflow ids, step ids, and source names match `^[A-Za-z0-9_-]+$`. The generic overloads (`AddWorkflow<T>`, `Step<T>`, `DependsOn<T>`, `Workflow<T>`) take a marker type instead of a string, camel-cased (`MeasureAndAlert` → `measureAndAlert`), so renames carry through.
- **Version.** Documents declare Arazzo `1.1.0` by default. A document whose `Version` is `ArazzoVersion.V1_0` must not use 1.1 features (`asyncapi` sources, `channelPath`, `action`, `correlationId`, `timeout`, `dependsOn` on steps, selectors, `$self`); validation fails if it does.
- **Values.** Outputs are runtime expressions or Selector Objects, never literals. Parameters take `ArazzoValue.FromLiteral(...)`, an expression, or an `ArazzoSelector`. Request bodies use `Payload`, `PayloadExpression` or `PayloadSelector`, plus `Replacement(...)`.
- **Reuse.** `AddComponentParameter`, `AddComponentInputs`, `AddComponentSuccessAction`, and `AddComponentFailureAction` fill `components`; `ParameterReference`, `OnSuccessReference`, `OnFailureReference`, and `WithInputsReference` refer to them.
- **Customize** with `AddDocumentTransformer` (object model, before validation) or `AddSerializedDocumentTransformer` (serialized text). `WithExtension` adds `x-*` fields.

## Startup validation

`ArazzoOptions.ValidateSourceReferencesOnStartup` is `true` by default. At startup, every step's `operationId`, `operationPath`, and `channelPath` into a self-wired source is resolved against the live documents, and a missing one throws `ArazzoStartupValidationException`. Steps into URL-only sources are not checked at startup; check them in CI with `dotnet arazzo validate --source` (see [ci](references/ci.md)).

Validation reads the documents as generated, before overlays and serialized-document transformers. Point `channelPath` at the key the generator writes.

Do not turn validation off to make startup pass. Fix the step, or the operation or channel it names.

## Analyzers

`BARAZZO*` diagnostics check builder code at compile time:

| Rule | Reports |
| --- | --- |
| BARAZZO001 | `AddOpenApi()` after `AddArazzo()` in the same method (build-time generation may miss Arazzo documents) |
| BARAZZO002 | An id or source name that does not match `^[A-Za-z0-9_-]+$` |
| BARAZZO003 | A step with no target, or more than one |
| BARAZZO004 | A channel action other than `send` or `receive` |
| BARAZZO005 | `WithCorrelationId` on a step that does not receive |
| BARAZZO006 | A step naming a source description the document never declares |
| BARAZZO007 | `DependsOn` or `Workflow` naming a workflow or step that does not exist |
| BARAZZO008 | A self-wired source pointing at a document name the project never registers |
| BARAZZO009 | A `Channel` step into a self-wired AsyncAPI source naming a channel no `[Channel]` declares; the message gives the key to use |

The analyzers only read inline code (constants, marker types, the lambdas passed to `AddArazzo`, `AddWorkflow`, and `Step`) and stay quiet when they cannot see the whole picture. Startup validation still covers what they skip.

## Build-time generation

With `Microsoft.Extensions.ApiDescription.Server` configured (see the `asyncapi` skill), `dotnet getdocument` writes the Arazzo documents in the same run as the OpenAPI and AsyncAPI ones. It starts the app, so a stale step fails the build. Files are JSON only; an Arazzo `v1` next to an OpenAPI `v1` is written as `<Project>_arazzo-v1.json`, and `ArazzoOptions.BuildTimeDocumentName` chooses another name. `AddArazzo()` and `AddAsyncApi()` can come in either order; `AddOpenApi()` must come before both.

## Verify

1. Start the app, or build with build-time generation: a stale reference fails with `ArazzoStartupValidationException`.
2. Request `/arazzo/<name>.json`.
3. `dotnet arazzo validate --file <file> --strict` and `dotnet arazzo lint --file <file>`.
4. For hand-written documents, `dotnet arazzo validate --file <file> --resolve-local-sources` or `--source name=<path>`.

## Troubleshooting

- `ArazzoStartupValidationException` naming a `channelPath`: the step uses the channel's address or declared name instead of the generated key, or the channel was renamed. BARAZZO009 suggests the key.
- A step into a partner's API is never checked: it is URL-only. Add a provider and `AddSelfWiredSource`, or check it in CI with `--source`.
- Build-time generation writes no Arazzo document: move `AddOpenApi()` before `AddArazzo()`.
- A 1.1 feature fails validation: the document's `Version` is `ArazzoVersion.V1_0`. Remove the feature or use 1.1.
- Workflows are never run by these packages. Do not add an endpoint that executes them: a hosted endpoint running arbitrary steps would let a document drive outbound requests from the application.
