---
name: likec4
description: Generate LikeC4 architecture models (.c4) from AsyncAPI documents and Arazzo workflows with dotnet asyncapi likec4 or Bielu.AspNetCore.AsyncApi.LikeC4, check hand-written models against the AsyncAPI documents with dotnet asyncapi likec4 check, and draw the model's views in the Scalar API Reference with Bielu.AspNetCore.LikeC4.Scalar (@bielu/scalar-likec4). Use when a team wants an architecture diagram of which services send which messages to which channels that follows the code, or a LikeC4 model shown next to its API documents.
---

# LikeC4 architecture models

[LikeC4](https://likec4.dev) describes architecture as code: elements, relationships, and views in `.c4` files that its tools render, export (PNG, Mermaid, D2, draw.io), and check. These packages generate a model from AsyncAPI documents, so the diagram of who sends what to whom follows the code, check a hand-written model against them, and render the model in Scalar.

Documentation: <https://apidescriptions.bielu.pl/articles/likec4.html>, `likec4-scalar.html`. Source and issues: <https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions>.

## Generate a model

Write each service's AsyncAPI document first, usually with build-time generation (see the `asyncapi` skill). Then:

```bash
dotnet asyncapi likec4 \
  --source orders=src/Orders/obj/orders.asyncapi.json \
  --source inventory=https://inventory.example.com/asyncapi/v1.json \
  --arazzo docs/checkout.arazzo.yaml \
  --output architecture/asyncapi.c4

npx likec4 start architecture                            # browse it
npx likec4 export png -o docs/architecture architecture  # render every view
```

Options: `--source [name=]<path|url>` (repeatable; a path may be a glob; without a name, the service is named after the file), `--arazzo [name=]<path|url>` (workflows become dynamic views), `--link <name>=<url>` (where readers find a document), `--output <path>`.

The generator is framework-free and can be called from code:

```csharp
using Bielu.AspNetCore.AsyncApi.LikeC4;

var model = AsyncApiLikeC4Generator.Generate(
    [
        new AsyncApiLikeC4Source("orders", File.ReadAllText("orders.asyncapi.json"))
        {
            Link = "https://orders.example.com/asyncapi/v1.json",
        },
        new AsyncApiLikeC4Source("inventory", File.ReadAllText("inventory.asyncapi.json")),
    ],
    [new ArazzoLikeC4Source("checkout", File.ReadAllText("checkout.arazzo.yaml"))]);

File.WriteAllText("architecture/asyncapi.c4", model);
```

Documents may be AsyncAPI 2.x or 3.x, JSON or YAML.

## What the model contains

| AsyncAPI | LikeC4 |
| --- | --- |
| each document | an `asyncapiService` element titled by `info.title` |
| each channel | an `asyncapiChannel` element, **one per address across all documents** |
| a `send` operation | `service -[asyncapiSend]-> channel` |
| a `receive` operation | `channel -[asyncapiReceive]-> service`, in the direction the message travels |
| a sender and a receiver of the same messages on a channel | a flow `sender -[asyncapiFlow]-> receiver` |

Views: `asyncapiChannels` (everything), `asyncapiServices` (services joined by flows), and one `asyncapi<Service>` per service. Each Arazzo workflow becomes a dynamic view `arazzo<WorkflowId>`, drawn as a sequence; `x-actor`/`x-actors` on steps and the document name who makes each call, and otherwise every arrow starts at the client.

Rules:

- **Channels meet by address.** A sender and a receiver connect only when their documents give the channel the same address. Check addresses match across services before blaming the generator for a missing flow; a 3.x channel without an address stays its document's own.
- **Directions come from the documents.** If a flow is reversed, the AsyncAPI operations are; fix the `[SendOperation]`/`[ReceiveOperation]` attributes, not the model.
- **Ids.** A service's id is its source name in camelCase (`orders-api` → `ordersApi`), a channel's its address (`orders.created` → `ordersCreated`). Keep source names distinct after camelCasing, or reordering sources swaps ids.
- **Do not edit the generated file.** It is rewritten on every run. Describe generated elements further in a file of your own (`extend ordersApi { ... }`); LikeC4 reads every `.c4` file in the workspace as one model.

## Check a hand-written model

```bash
npx likec4 export json -o likec4.json architecture
dotnet asyncapi likec4 check --model likec4.json --source orders=obj/orders.json --source inventory=obj/inventory.json --strict
```

It reports relationships with no operation behind them, operations the model does not draw, and metadata naming nothing. Sources are named the way the model's `asyncapi` metadata names them. Run it in CI to keep a hand-drawn model honest.

## Show it in Scalar

```bash
dotnet add package Bielu.AspNetCore.LikeC4.Scalar
npx likec4 export json -o wwwroot/architecture.likec4.json architecture
```

```csharp
app.MapStaticAssets();       // serves wwwroot/architecture.likec4.json; the package adds no endpoint for the model
app.MapScalarLikeC4Assets(); // serves /bielu/scalar/likec4/plugin.js

app.MapScalarApiReference(options => options
    .AddAsyncApiDocument("v1", "Events")
    .AddLikeC4Document("architecture", "Architecture") // /{documentName}.likec4.json by default; routePattern: for another
    .WithLikeC4());
```

- The plugin draws the layout `likec4 export json` writes, so the browser needs neither LikeC4 nor Graphviz. Re-export after regenerating the model.
- A custom asset path must be the same in `MapScalarLikeC4Assets(path)` and `WithLikeC4(path)`.
- Aspire: `Bielu.AspNetCore.LikeC4.Scalar.Aspire`, `builder.AddScalarApiReference().WithLikeC4().WithApiReference(api, o => o.AddLikeC4Document("architecture", "Architecture"))`. The plugin loads from jsDelivr, pinned; `pluginUrl:` hosts it elsewhere.
- It needs `@scalar/api-reference` 1.80.0 or later (`Scalar.AspNetCore` 3.0.1+, `Scalar.Aspire` 1.0.2+).

Before installing: `@bielu/scalar-likec4` is listed under Scalar's Community Plugins, published by Arkadiusz Biel (`bielu`) under the MIT license from <https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions>. It is not delivered, reviewed, or supported by Scalar, and it is before 1.0; check the version with `npm view @bielu/scalar-likec4 version` and pin it when loading by URL.

## Verify

1. `npx likec4 validate architecture` (or `likec4 start`) reads the model without errors.
2. The `asyncapiServices` view shows the flows the team expects; a missing flow usually means mismatched channel addresses.
3. In Scalar, the views appear in the sidebar and render.
