# AGENTS.md

Guidance for coding agents working in this project.

## What this project is

An ASP.NET Core gRPC service, created from the `asyncapi-grpc` template, that describes its RPCs with [AsyncAPI](https://www.asyncapi.com/) using Bielu.AspNetCore.AsyncApi.

- `Protos/greet.proto` defines the service; `Services/GreeterService.cs` implements it.
- `Program.cs` registers gRPC and AsyncAPI, serves the document at `/asyncapi/v1.json`, and renders it with Scalar at `/scalar`, where the gRPC console calls the service over gRPC-Web.

## AsyncAPI rules

- Channels and operations come from attributes: `[AsyncApi]` on the class or interface, `[Channel]` for the address, and `[SendOperation]` or `[ReceiveOperation]` with the message type.
- **Direction is the application's point of view.** `[SendOperation]` is a message this application sends or pushes. `[ReceiveOperation]` is a message it receives, such as a method clients invoke or a message it consumes. Do not choose them from the client's side.
- The `Summary` on an operation and the XML doc comments on message types end up in the document; keep them accurate when the code changes.
- After changing the `.proto` file or the service, run the app, check `/asyncapi/v1.json`, and try the call in the gRPC console at `/scalar`.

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
