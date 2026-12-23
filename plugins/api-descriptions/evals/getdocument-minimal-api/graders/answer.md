---
type: llm
---

The answer says `dotnet asyncapi getdocument` only supports apps that expose `CreateHostBuilder`, `CreateWebHostBuilder` or `BuildWebHost`, so it does not fit a minimal API, and recommends `Microsoft.Extensions.ApiDescription.Server` with `OpenApiGenerateDocuments`/`OpenApiGenerateDocumentsOnBuild` (and optionally `OpenApiDocumentsDirectory`) in the project file. It fails if it recommends `dotnet asyncapi getdocument` for this app without that caveat.
