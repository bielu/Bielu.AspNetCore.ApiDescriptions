---
name: overlay
description: Write, validate, and apply OpenAPI Overlay documents (1.0 and 1.1) to OpenAPI, AsyncAPI, and Arazzo descriptions with Bielu.Overlay.NET, the dotnet overlay CLI, and the ASP.NET Core pipeline packages (Bielu.AspNetCore.AsyncApi.Overlay, Bielu.AspNetCore.Arazzo.Overlay) that apply overlays to served and build-time documents. Use when an API description needs a repeatable, reviewable transformation, such as a public copy without internal channels, partner metadata, or rebranding, or when a project references a Bielu Overlay package.
---

# Overlays

An [Overlay](https://spec.openapis.org/overlay/latest.html) is a small JSON or YAML document of ordered `actions`. Each action selects nodes with a JSONPath `target` and merges into them (`update`), copies into them (`copy`), or deletes them (`remove`). It keeps a transformation of an API description as a reviewable file instead of code.

The engine works on `JsonNode` trees, so it applies to OpenAPI, AsyncAPI, and Arazzo documents. Only OpenAPI targets are sanctioned by the specification; AsyncAPI and Arazzo targets are this library's extension. Overlays written for OpenAPI stay portable to other tools.

Documentation: <https://apidescriptions.bielu.pl/articles/overlay/overview.html>. Source and issues: <https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions>. The libraries are before 1.0 and may change.

## Choose the tool

| Need | Use |
| --- | --- |
| Transform the AsyncAPI or Arazzo document an ASP.NET Core app serves (and writes at build time) | `Bielu.AspNetCore.AsyncApi.Overlay` or `Bielu.AspNetCore.Arazzo.Overlay`, `options.AddOverlay(...)` |
| Transform description files in CI or a script | `Bielu.Overlay.Cli` (`dotnet overlay apply`) |
| Transform documents in your own code | `Bielu.Overlay.NET` (+ `Bielu.Overlay.NET.Readers` for YAML/JSON input); see [library](references/library.md) |
| A change expressible on the object model, inside the app | Prefer a document transformer (`AddDocumentTransformer`); it is typed and cannot produce a malformed document |

## Write an overlay

Declare `overlay: 1.1.0` unless a tool that reads the overlay only supports 1.0.0.

```yaml
overlay: 1.1.0
info:
  title: Public distribution of the Orders events
  version: 1.0.0
actions:
  # Remove the channel together with everything that only it uses: the operations that point to it,
  # and its message and payload schema, so no $ref dangles and no internal contract stays behind.
  - target: $.operations[?@.channel['$ref'] == '#/channels/internalDebug']
    description: Operations on the internal channel
    remove: true
  - target: $.channels.internalDebug
    description: Internal diagnostics channel, not for partners
    remove: true
  - target: $.components.messages.debugSnapshot
    remove: true
  - target: $.components.schemas.DebugSnapshot
    remove: true
  - target: $.info
    update:
      description: Public event API for partners
      x-audience: partner
```

When an overlay removes part of an API, remove everything that refers to it or exists only for it. `Strict` only checks that each target matched something. It does not notice an operation left pointing at a removed channel, or internal messages and schemas left in `components`. Validate the result with `dotnet asyncapi validate --file public.json --strict`, which fails on a dangling `$ref`. Then check `components` by eye, because unused components are still valid. For an application's own AsyncAPI document, excluding the internal members at generation time (`AddExcludedTag("internal")` with `[AsyncApiTags("internal")]`, see the `asyncapi` skill) drops the channel, its operations and its messages together, and is usually safer than redacting afterwards.

Targeting depends on the collection's shape:

| Specification | Collection | Shape | Target |
| --- | --- | --- | --- |
| OpenAPI | `paths` | map keyed by path | `$.paths['/items']` |
| AsyncAPI | `channels`, `operations`, `components.*` | map keyed by id | `$.channels.lightMeasured` |
| Arazzo | `workflows`, `steps`, `sourceDescriptions` | array of objects with an id field | `$.workflows[?@.workflowId == 'measureAndAlert']` |

Every Arazzo target is an RFC 9535 filter expression, another reason to use 1.1.0.

AsyncAPI channel keys are the keys the generator writes, not the `[Channel]` name: in AsyncAPI 3, characters outside `[A-Za-z0-9._-]` are removed (`orders/{id}` → `ordersid`). Read the generated document for the exact key before writing a target.

Semantics:

- Actions apply in order, each to the result of the previous one.
- `update` on an object merges recursively; on an array it concatenates an array or appends one entry (1.1.0); on a primitive it replaces it (1.1.0 only). Arrays met inside a recursive merge are replaced, not concatenated. A `null` `update` is ignored; use `remove` to delete.
- `copy` (1.1.0) takes a JSONPath selecting one node and applies it like `update`. Combine it with `remove` to move or rename.
- When an action sets several of `remove`, `copy`, `update`, the precedence is `remove` > `copy` > `update`; the validator warns.
- A 1.1.0 feature in an overlay that declares `overlay: 1.0.0` is an error.
- `extends` is never fetched.

## Apply in an ASP.NET Core app

```bash
dotnet add package Bielu.AspNetCore.AsyncApi.Overlay   # AsyncAPI documents
dotnet add package Bielu.AspNetCore.Arazzo.Overlay     # Arazzo documents
```

```csharp
using Bielu.AspNetCore.AsyncApi.Overlay;

builder.Services.AddAsyncApi("public", options =>
{
    options.AddOverlay("overlays/strip-internal.yaml") // applied first
           .AddOverlay("overlays/rebrand.yaml")        // then this one
           .ConfigureOverlays(apply => apply.Strict = true);
});
```

`ArazzoOptions` has the same `AddOverlay` and `ConfigureOverlays` in `Bielu.AspNetCore.Arazzo.Overlay`. `AddOverlay` also takes an `OverlayDocument` or an `OverlaySource`.

- Overlays apply at the serialization boundary: to the `MapAsyncApi()`/`MapArazzo()` endpoints in JSON and YAML, and to build-time generation, so the committed and served documents agree.
- `Strict` makes a `target` that matches nothing an error. Turn it on: a target that stopped matching is an overlay that stopped working.
- Failures throw `OverlayApplicationException`: the endpoint answers `500` with a problem response (never a half-transformed `200`), and build-time generation fails the build.
- Files are read once, on first use; changing one needs a restart. A missing file fails the first request, not startup.
- YAML output loses comments and follows the tree's key order.
- Arazzo startup validation runs before overlays, so a step must reference the key the generator writes, not one an overlay renames.

## Apply with the CLI

```bash
dotnet tool install -g Bielu.Overlay.Cli

dotnet overlay apply --file asyncapi.json --overlay strip-internal.yaml --overlay rebrand.yaml --output public.json --strict
dotnet overlay validate --file "overlays/*.yaml" --strict
```

- `apply` applies overlays in the order given. Output format follows `--format json|yaml`, else the `--output` extension, else JSON on standard output. Nothing is written when application reports errors.
- `validate` checks overlays without a target document: required fields, at least one action, JSONPath that parses, `copy` only in 1.1.0.
- Use `--strict` in CI on both.

## Verify

1. `dotnet overlay validate --file <overlay> --strict`.
2. Apply to the real document with `--strict` (or `Strict = true` in the app) and confirm no target matched zero nodes.
3. Inspect the output for the intended change, and validate it with the description's own validator (`dotnet asyncapi validate`, `dotnet arazzo validate`).

## Troubleshooting

- A target matched nothing: the key differs from what the generator writes (AsyncAPI channel keys), or an Arazzo target is written as a map path instead of a filter.
- An array was replaced instead of extended: the array was reached inside a merge. Target the array itself to concatenate.
- `500` from the document endpoint: an `OverlayApplicationException`; the log names the overlay and the failing action.
