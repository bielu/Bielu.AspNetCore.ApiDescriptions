# Agent Skills

The repository ships an agent plugin, `api-descriptions`, in [`plugins/api-descriptions`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/plugins/api-descriptions). It holds one skill per package family, so an agent loads only the guidance for the packages an application uses. Installing the plugin installs every skill.

| Skill | Covers |
| --- | --- |
| `asyncapi` | Generating AsyncAPI documents with `Bielu.AspNetCore.AsyncApi`: protocols and bindings, payload formats, CloudEvents, filtering, transformers, versioning, Wolverine, overlays, Native AOT, build-time generation, the `dotnet asyncapi` CLI, merging, templates, the Scalar consoles, and mocking with `@scalar/mock-server` |
| `arazzo` | Arazzo workflows with `Bielu.AspNetCore.Arazzo` and `Bielu.Arazzo.NET`: the workflow builder, self-wired sources and startup validation, the `BARAZZO` analyzers, build-time generation, the `dotnet arazzo` CLI in CI, and the Scalar Arazzo plugin |
| `openrpc` | OpenRPC documents for JSON-RPC servers with `Bielu.AspNetCore.OpenRpc`: describing a target class, StreamJsonRpc, `rpc.discover`, build-time generation, the `dotnet openrpc` CLI, and the Scalar OpenRPC plugin with its Try it console |
| `overlay` | Writing, validating and applying Overlay documents with `Bielu.Overlay.NET`, the `dotnet overlay` CLI, and the pipeline packages that apply overlays to the AsyncAPI and Arazzo documents an app serves |
| `api-discovery` | Publishing an app's API descriptions: the RFC 9727 API catalog, the read-only xRegistry of AsyncAPI messages and schemas, and the experimental MCP server for AI agents |
| `likec4` | LikeC4 architecture models generated from AsyncAPI documents and Arazzo workflows, `dotnet asyncapi likec4 check` for hand-written models, and the LikeC4 view in Scalar |
| `api-descriptions-migration` | Upgrading to the current major version, or migrating from Saunter: the Publish/Subscribe → Receive/Send inversion, changed operation ids, removed members, stricter Arazzo validation, and checking the result with `dotnet asyncapi diff` |

## Claude Code

Add the marketplace, then install the plugin from it:

```text
/plugin marketplace add bielu/Bielu.AspNetCore.ApiDescriptions
/plugin install api-descriptions@bielu
```

`bielu` is the marketplace's name, from `.claude-plugin/marketplace.json`.

## Codex

Add the marketplace, then install `api-descriptions` from the plugin directory:

```bash
codex plugin marketplace add bielu/Bielu.AspNetCore.ApiDescriptions
```

Codex reads the marketplace from `.agents/plugins/marketplace.json` and the plugin's portable `plugin.json`. Both follow the format OpenAI documents for Codex plugins, but the Codex installation has not been tested yet.

## Other agents

The [`skills`](https://www.npmjs.com/package/skills) CLI installs the skills on their own, for Cursor, GitHub Copilot, and other agents:

```bash
npx skills add bielu/Bielu.AspNetCore.ApiDescriptions --skill asyncapi --skill arazzo --skill openrpc --skill overlay --skill api-discovery --skill likec4 --skill api-descriptions-migration
```

Add `--agent <name>` to install for specific agents, or `--global` to make the skills available in every project.

## Use with Scalar's skills

Scalar publishes its own skills, `scalar-api-reference` and `scalar-mock-server`. They cover Scalar configuration that does not depend on these packages, and the `asyncapi` skill points to them for it:

```bash
npx skills add scalar/scalar --skill scalar-api-reference
npx skills add scalar/scalar --skill scalar-mock-server
```

Where the skills meet, `asyncapi` says what differs for documents generated here. The main difference is direction. This library writes `action` from the application's point of view, while `@scalar/mock-server` treats `receive` as a message the client receives. A mock built from a generated document therefore sends messages in the opposite direction from the real application, and it does not stream channels that the application sends on.

## Keeping the skills in sync with the code

CI runs `scripts/check-skill-identifiers.mjs` on every pull request. It reads the code spans and code blocks in the skills and checks that every name that looks like this repository's API is still in a `PublicAPI.*.txt` file. Those names are the ones containing a family name such as `AsyncApi`, `Arazzo`, `OpenRpc` or `Overlay`, plus `Add…`/`Map…`/`With…` calls and attributes. Where a skill says where a name comes from, the lookup is qualified. A call on a lambda parameter, as in `AddArazzo(options => options.AddOverlay(...))`, must be declared on that parameter's type. A table row that names a `Bielu.*` package must use only that package's API. So renaming Arazzo's `AddOverlay` fails even though the AsyncAPI package still exports one. It also checks that every analyzer rule id still exists. A rename in `src/` that a skill still uses fails the build. Names from other libraries, such as Scalar and ASP.NET Core, are listed in `scripts/skill-identifiers.allow.txt`.

## Evaluating the skills

`plugins/api-descriptions/evals` holds cases for `claude plugin eval`. Each one is a task an agent tends to get wrong without the skills, graded on the answer:

| Case | Checks that the agent |
| --- | --- |
| `signalr-hub-directions` | marks a hub method clients call `[ReceiveOperation]` and a client callback `[SendOperation]` |
| `arazzo-channel-key` | addresses a channel by its generated key (`ordersid`), not its declared address |
| `build-time-openapi-order` | calls `AddOpenApi()` before `AddAsyncApi()` when both documents are generated at build time |
| `getdocument-minimal-api` | uses `Microsoft.Extensions.ApiDescription.Server`, not `dotnet asyncapi getdocument`, for a minimal API |
| `overlay-arazzo-target` | removes an Arazzo workflow (`remove: true`, not an update) through a filter expression, and applies the overlay in strict mode |
| `mock-sse-stream` | knows `@scalar/mock-server` does not stream a channel the application sends on |
| `migrate-publish-subscribe` | upgrades 1.x attributes to 3.x by the inversion (`[PublishOperation]` → `[ReceiveOperation]`), fixes the namespace, and warns that default operation ids change |

Each case also runs without the plugin, so the report shows what the skills add. A run costs money on your own Claude credentials, so it is not part of CI:

```bash
cd plugins/api-descriptions
claude plugin eval . --runs 3 --no-publish
```

Add a case when a skill gains guidance worth protecting: a folder with `prompt.md` and `graders/`. Prefer `regex` graders where the answer has a fixed form, and an `llm` grader only where it does not.

