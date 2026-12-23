# Templates

Bielu.AspNetCore.AsyncApi provides a set of `dotnet new` templates to help you get started quickly with AsyncAPI in various project types.

## Installation

Install the template pack from NuGet:

```bash
dotnet new install Bielu.AspNetCore.AsyncApi.Templates
```

## Available Templates

### Web API (`asyncapi-webapi`)

Creates a minimal ASP.NET Core Web API project pre-configured with AsyncAPI and Scalar UI.

```bash
dotnet new asyncapi-webapi -n MyAsyncApiApp
```

### SignalR (`asyncapi-signalr`)

Creates a SignalR project with AsyncAPI documentation for the Hub and the interactive SignalR console enabled in Scalar.

```bash
dotnet new asyncapi-signalr -n MySignalRApp
```

### gRPC (`asyncapi-grpc`)

Creates a gRPC service project with AsyncAPI documentation and the interactive gRPC console enabled in Scalar.

```bash
dotnet new asyncapi-grpc -n MyGrpcApp
```

### Console Application (`asyncapi-console`)

Creates a Worker Service console application with AsyncAPI attributes for documenting background processing tasks.

```bash
dotnet new asyncapi-console -n MyWorkerApp
```

### Whole Solution (`asyncapi-sln`)

Creates a multi-project solution following best practices, including:
- **Contracts**: A shared library for messages and AsyncAPI attributes.
- **API**: A Web API project.
- **Worker**: A background service project.

```bash
dotnet new asyncapi-sln -n MySystem
```

## Usage

After creating a project from a template, you can run it immediately:

```bash
cd MyAsyncApiApp
dotnet run
```

The AsyncAPI documentation will be available at:
- JSON: `http://localhost:5000/asyncapi/v1.json`
- UI: `http://localhost:5000/scalar`

## Customization

Pick the target framework with `--Framework`. Every template accepts `net10.0` (the default) and `net11.0`:

```bash
dotnet new asyncapi-webapi -n MyApp --Framework net11.0
```

The choice reaches every generated project. That includes all three projects of `asyncapi-sln`, and the
`Microsoft.Extensions.Hosting` version of the console and worker projects, which has to match the framework
(10.0.x for `net10.0`, 11.0.x for `net11.0`). Other values are rejected; see
[Supported .NET versions](supported-dotnet-versions.md) for which frameworks the packages support.

### Guidance for coding agents

Every template adds an `AGENTS.md` at the root of what it generates. Coding agents such as Codex, Claude Code, GitHub Copilot and Cursor read it as project instructions. It describes the generated layout and the rule agents most often get wrong: `[SendOperation]` and `[ReceiveOperation]` are chosen from the application's point of view. It also points to the [`api-descriptions` agent plugin](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/plugins/api-descriptions).

To leave it out, pass `--AgentsMd false`:

```bash
dotnet new asyncapi-webapi -n MyApp --AgentsMd false
```
