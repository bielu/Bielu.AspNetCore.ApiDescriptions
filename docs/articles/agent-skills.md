# Agent Skills

The repository ships an agent plugin, `api-descriptions`, in [`plugins/api-descriptions`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/plugins/api-descriptions). It is meant to hold one skill per specification family, so an agent loads only the guidance for the packages an application uses; `asyncapi` is the first. Installing the plugin installs every skill it holds.

| Skill | Covers |
| --- | --- |
| `asyncapi` | Generating AsyncAPI documents with `Bielu.AspNetCore.AsyncApi`: protocols and bindings, payload formats, CloudEvents, filtering, transformers, versioning, Wolverine, overlays, Native AOT, build-time generation, the `dotnet asyncapi` CLI, merging, templates, the Scalar consoles, and mocking with `@scalar/mock-server` |

## Claude Code

```text
/plugin install api-descriptions --marketplace bielu/Bielu.AspNetCore.ApiDescriptions
```

Or add the marketplace first, then install from it:

```text
/plugin marketplace add bielu/Bielu.AspNetCore.ApiDescriptions
/plugin install api-descriptions@bielu
```

## Codex

Add the marketplace, then install `api-descriptions` from the plugin directory:

```bash
codex plugin marketplace add bielu/Bielu.AspNetCore.ApiDescriptions
```

Codex reads the marketplace from `.agents/plugins/marketplace.json` and the plugin's portable `plugin.json`. Both follow the format OpenAI documents for Codex plugins, but the Codex installation has not been tested yet.

## Other agents

The [`skills`](https://www.npmjs.com/package/skills) CLI installs the skills on their own, for Cursor, GitHub Copilot, and other agents:

```bash
npx skills add bielu/Bielu.AspNetCore.ApiDescriptions --skill asyncapi
```

Add `--agent <name>` to install for specific agents, or `--global` to make the skills available in every project.

## Use with Scalar's skills

Scalar publishes its own skills, `scalar-api-reference` and `scalar-mock-server`. They cover Scalar configuration that does not depend on these packages, and the `asyncapi` skill points to them for it:

```bash
npx skills add scalar/scalar --skill scalar-api-reference
npx skills add scalar/scalar --skill scalar-mock-server
```

Where the skills meet, `asyncapi` says what differs for documents generated here. The main difference is direction. This library writes `action` from the application's point of view, while `@scalar/mock-server` treats `receive` as a message the client receives. A mock built from a generated document therefore sends messages in the opposite direction from the real application, and it does not stream channels that the application sends on.
