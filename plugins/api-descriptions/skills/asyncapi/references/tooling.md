# Tooling: CLI, merging, templates

## dotnet asyncapi

```bash
dotnet tool install -g Bielu.AspNetCore.AsyncApi.Cli   # or as a local tool in a tool manifest
```

| Command | Use |
| --- | --- |
| `getdocument --assembly MyApp --assembly-path bin/Debug/net10.0/MyApp.dll --output ./docs --project MyApp` | Write the documents of a built application without running it. Only for applications that expose `CreateHostBuilder(string[])`, `CreateWebHostBuilder(string[])` or `BuildWebHost(string[])`; minimal `WebApplication` apps use `Microsoft.Extensions.ApiDescription.Server` instead. `--document <name>` writes one document, `--file-name` overrides its name. |
| `validate --file "./docs/*.json" --strict` | Validate against the AsyncAPI specification. `--format json` for machine-readable output. |
| `diff --base old.json --head new.json --fail-on-breaking` | Report breaking and non-breaking changes; exits with `1` on a breaking change. `--format markdown` for a pull request comment. |
| `merge --source a.json --source https://example.com/b.json --output merged.json --title "Unified API"` | Merge documents; `--prefix` per source avoids key collisions. |
| `likec4 --source orders=obj/orders.json --output architecture/asyncapi.c4` | Generate a LikeC4 architecture model from several services' documents; `likec4 check` checks a hand-written one. See the `likec4` skill. |

In CI, a common sequence is: build, `getdocument`, `validate --strict`, then `diff --fail-on-breaking` against the main branch's document.

## Merging behind a gateway

`Bielu.AspNetCore.AsyncApi.Merger` merges downstream services' documents into one: at build time with `dotnet asyncapi merge`, or at runtime in the gateway:

```csharp
builder.Services.AddAsyncApiMerge(options =>
{
    options.AddSource("https://orders.internal/asyncapi/v1.json", keyPrefix: "orders");
    options.AddSource("https://inventory.internal/asyncapi/v1.json", keyPrefix: "inventory");
    options.CacheDuration = TimeSpan.FromMinutes(5);
});

app.MapMergedAsyncApi(); // GET /asyncapi/merged.json
```

A key prefix keeps channels and components with the same name in two services apart. `HttpTimeout`, `Info`, and `DefaultContentType` are on the same options. To merge documents you already hold, call the static `AsyncApiDocumentMerger.MergeDocuments(...)`.

## Templates

```bash
dotnet new install Bielu.AspNetCore.AsyncApi.Templates
```

| Template | Creates |
| --- | --- |
| `asyncapi-webapi` | Minimal Web API with AsyncAPI and the Scalar UI |
| `asyncapi-signalr` | SignalR hub with the SignalR console in Scalar |
| `asyncapi-grpc` | gRPC service with the gRPC console in Scalar |
| `asyncapi-console` | Worker service documenting background processing |
| `asyncapi-sln` | Solution with a Contracts library, a Web API, and a Worker |

Use a template for a new application. For an existing one, add packages instead.

The `asyncapi-signalr` and `asyncapi-grpc` templates call `WithSignalRClient()`/`WithGrpcClient()` but do not map the console's script, so the console does not load until you add `app.MapScalarSignalRAssets()` or `app.MapScalarGrpcAssets()`. The gRPC one also needs the `Grpc.AspNetCore.Web` package and `app.UseGrpcWeb(new GrpcWebOptions { DefaultEnabled = true })` before `MapGrpcService`. A fix to the templates is pending.
