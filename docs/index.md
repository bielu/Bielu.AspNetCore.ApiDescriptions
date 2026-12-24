---
_disableAffix: true
---

<div class="landing-hero">

# Bielu API Descriptions

Document events, JSON-RPC methods, and workflows. Generate descriptions from ASP.NET Core or bring your existing documents to Scalar.

<div class="landing-actions">

[Generate an API description](#choose-a-specification)
[Add a Scalar plugin](articles/npm/overview.md)

</div>

[Supported .NET versions](articles/supported-dotnet-versions.md) · [API reference](api/index.md) · [GitHub](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions)

</div>

## Choose a specification

<div class="landing-cards">

<div class="landing-card">

### AsyncAPI

Generate documentation for events, message channels, and the operations that send or receive them.

[Get started with AsyncAPI →](articles/getting-started.md)

</div>

<div class="landing-card">

### OpenRPC

Describe a JSON-RPC API from its .NET target class or show an existing OpenRPC document in Scalar.

[Get started with OpenRPC →](articles/openrpc.md)

</div>

<div class="landing-card">

### Arazzo

Describe a workflow that calls several API operations, including HTTP requests and messages.

[Get started with Arazzo →](articles/arazzo/overview.md)

</div>

<div class="landing-card">

### Overlay

Apply repeatable changes to OpenAPI, AsyncAPI, and Arazzo documents.

[Get started with Overlay →](articles/overlay/overview.md)

</div>

</div>

<a id="npm-packages"></a>

## Publish and browse

- **Scalar plugins** show OpenRPC, Arazzo, and LikeC4 documents and add interactive messaging consoles. [Find a Scalar plugin →](articles/npm/overview.md)
- **API Catalog** lists the API descriptions an ASP.NET Core app serves. [Set up an API catalog →](articles/api-catalog/overview.md)

## Work with coding agents

- **Agent skills** teach Claude Code, Codex, Cursor, GitHub Copilot and other agents to use these packages, one skill per package family. [Install the agent skills →](articles/agent-skills.md)
- **MCP server** (experimental) gives AI agents read-only access to the API descriptions an app serves. [Set up the MCP server →](articles/mcp.md)
