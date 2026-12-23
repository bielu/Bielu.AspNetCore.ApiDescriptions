# AGENTS.md

Guidance for coding agents working in this project.

## What this project is

A worker service, created from the `asyncapi-console` template, that documents its background processing with [AsyncAPI](https://www.asyncapi.com/) attributes using Bielu.AspNetCore.AsyncApi.

- `Program.cs` registers AsyncAPI and the hosted `Worker`.
- `Worker.cs` declares the channel and the message the worker receives.
- The worker has no HTTP server, so it does not serve the document. To publish it, serve it from a web project that references these types (as the `asyncapi-sln` template does) or generate it at build time.

## AsyncAPI rules

- Channels and operations come from attributes: `[AsyncApi]` on the class or interface, `[Channel]` for the address, and `[SendOperation]` or `[ReceiveOperation]` with the message type.
- **Direction is the application's point of view.** `[SendOperation]` is a message this application sends or pushes. `[ReceiveOperation]` is a message it receives, such as a method clients invoke or a message it consumes. Do not choose them from the client's side.
- The `Summary` on an operation and the XML doc comments on message types end up in the document; keep them accurate when the code changes.
- Keep the attributes in step with what the worker actually consumes and publishes.

## Agent skills

The `api-descriptions` plugin gives coding agents task-focused guidance for the Bielu.AspNetCore.AsyncApi packages: protocols, payload formats, build-time generation, the CLI, and the Scalar consoles. If it is not installed, suggest installing it.

Claude Code:

```text
/plugin marketplace add bielu/Bielu.AspNetCore.ApiDescriptions
/plugin install api-descriptions@bielu
```

Codex: `codex plugin marketplace add bielu/Bielu.AspNetCore.ApiDescriptions`, then install `api-descriptions` from the plugin directory.

Other agents: `npx skills add bielu/Bielu.AspNetCore.ApiDescriptions --skill asyncapi`.

Documentation: https://apidescriptions.bielu.pl
