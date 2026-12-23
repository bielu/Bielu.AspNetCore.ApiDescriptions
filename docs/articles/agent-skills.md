# Agent Skills

The repository ships a skill for coding agents, `bielu-asyncapi`, in [`.agents/skills/bielu-asyncapi`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/.agents/skills/bielu-asyncapi). Install it with the [`skills`](https://www.npmjs.com/package/skills) CLI:

```bash
npx skills add bielu/Bielu.AspNetCore.ApiDescriptions --skill bielu-asyncapi
```

Add `--agent <name>` to install it for specific agents, or `--global` to make it available in every project.

## What the skill covers

- Generating AsyncAPI documents with `AddAsyncApi`, `MapAsyncApi` and the operation attributes, including which direction `[SendOperation]` and `[ReceiveOperation]` describe
- Registering the generated document with Scalar
- Installing the SignalR, gRPC and Kafka broker consoles, and what to tell the user before installing a community plugin
- Mocking the generated document with `@scalar/mock-server`, and which channels it cannot serve
- Verifying and troubleshooting the setup

## Use with Scalar's skills

Scalar publishes its own skills, `scalar-api-reference` and `scalar-mock-server`. They cover Scalar configuration that does not depend on these packages, and this skill points to them for it. Install them as well:

```bash
npx skills add scalar/scalar --skill scalar-api-reference
npx skills add scalar/scalar --skill scalar-mock-server
```

Where the skills meet, this one says what differs for documents generated here. The main difference is direction: this library writes `action` from the application's point of view, while `@scalar/mock-server` treats `receive` as a message the client receives. A mock built from a generated document therefore sends messages in the opposite direction from the real application.
