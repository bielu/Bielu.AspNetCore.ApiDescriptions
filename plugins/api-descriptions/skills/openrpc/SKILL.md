---
name: openrpc
description: Generate, serve, validate, and diff OpenRPC documents for JSON-RPC 2.0 APIs in .NET with Bielu.AspNetCore.OpenRpc, including StreamJsonRpc targets, rpc.discover, build-time generation, the dotnet openrpc CLI, the framework-free Bielu.OpenRpc.NET libraries, and the Scalar OpenRPC plugin with its Try it console (@bielu/scalar-openrpc). Use when a .NET application exposes a JSON-RPC server, references a Bielu OpenRPC package, or needs an OpenRPC document shown or called from Scalar.
---

# OpenRPC for .NET

[OpenRPC](https://spec.open-rpc.org/) describes [JSON-RPC 2.0](https://www.jsonrpc.org/specification) APIs, as OpenAPI describes HTTP APIs. `Bielu.AspNetCore.OpenRpc` generates an OpenRPC document from the class a JSON-RPC server exposes, serves it, writes it at build time, and returns it from `rpc.discover`.

Documentation: <https://apidescriptions.bielu.pl/articles/openrpc.html>. Source and issues: <https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions>. A complete example is `src/examples/JsonRpcCalculator` in that repository.

## Choose packages

| Need | Package | Read |
| --- | --- | --- |
| Generate and serve the document of an ASP.NET Core JSON-RPC server | `Bielu.AspNetCore.OpenRpc` | this file |
| The server uses StreamJsonRpc | `Bielu.AspNetCore.OpenRpc.StreamJsonRpc` | this file |
| Read, validate, or write OpenRPC documents without ASP.NET Core | `Bielu.OpenRpc.NET`, `Bielu.OpenRpc.NET.Readers` | [library](references/library.md) |
| Validate, diff, or convert documents in CI | `Bielu.OpenRpc.Cli` (`dotnet openrpc`) | [library](references/library.md) |
| Browse and call methods in Scalar | `Bielu.AspNetCore.OpenRpc.Scalar`, `.Scalar.Aspire`, or `@bielu/scalar-openrpc` | [scalar](references/scalar.md) |

## Generate the document

```bash
dotnet add package Bielu.AspNetCore.OpenRpc
```

```csharp
builder.Services.AddOpenRpc(options => options
    .WithInfo("Calculator", "1.0.0")
    .AddServer("ws://localhost:5000/rpc")
    .AddMethods<Calculator>());

var app = builder.Build();
app.MapOpenRpc(); // GET /openrpc/v1.json
```

`AddMethods<T>()` describes every public instance method of `T`, the way JSON-RPC libraries expose a target object:

| C# | OpenRPC |
| --- | --- |
| method name, or `[OpenRpcMethod("name")]` | `name`; pass `nameTransform` to `AddMethods` to camelCase |
| parameters, except `CancellationToken` | `params`, in order |
| parameter with a default value | not `required`; every other parameter is `required: true`, even a nullable or `[Optional]` one |
| nullable reference type | a schema that also allows `null` |
| return type, `Task<T>`/`ValueTask<T>` unwrapped | `result` |
| `void`, `Task`, `ValueTask` | `result` with a `null` schema; with `[OpenRpcMethod(IsNotification = true)]`, no `result` |
| `[OpenRpcError(code, message)]` on method or class | `errors` |
| `[EndpointSummary]`, `[EndpointDescription]`, `[Description]` | `summary`, `description` |
| `[Tags]` | `tags` |
| `[Obsolete]` | `deprecated: true` |
| `[ExcludeFromDescription]`, static methods, property accessors, `Dispose` | left out |

Methods described another way: `AddMethod(new OpenRpcMethod { ... })`, or a source of them with `AddMethodProvider(...)`. Methods appear in the order added, and each name must be unique.

Rules:

- **Match the wire names.** The document must name methods and params the way the server dispatches them. With StreamJsonRpc, use the StreamJsonRpc package below rather than `AddMethods<T>()`.
- **Match the serializer.** Schemas come from `System.Text.Json`'s `JsonSchemaExporter` with `OpenRpcOptions.SerializerOptions`. Set it to the options the JSON-RPC server serializes with; the default is the web defaults (camelCase, numbers as numbers). Under Native AOT, its `TypeInfoResolver` must be a source-generated context covering every parameter and result type.
- **Servers.** `AddServer` takes the URL clients use, `ws://`/`wss://` or `http://`/`https://`. Scalar's Try it console picks the transport from that scheme and runs in the browser, so the URL must be reachable from it.
- **Customize** with `AddDocumentTransformer(...)` (object model, before validation) or `AddSerializedDocumentTransformer(...)` (serialized text; applies to the endpoint, build-time output, and `rpc.discover`).

## StreamJsonRpc

```bash
dotnet add package Bielu.AspNetCore.OpenRpc.StreamJsonRpc
```

Pass the same `JsonRpcTargetOptions` to both sides, so names and params match what StreamJsonRpc dispatches:

```csharp
var targetOptions = new JsonRpcTargetOptions { MethodNameTransform = CommonMethodNameTransforms.CamelCase };

builder.Services.AddOpenRpc(options => options.AddStreamJsonRpcTarget<Calculator>(targetOptions));

// For each connection:
jsonRpc.AddLocalRpcTarget(calculator, targetOptions);
jsonRpc.AddOpenRpcDiscovery(app.Services); // answers rpc.discover
```

It reads `[JsonRpcMethod]`, `[JsonRpcParameter]`, `[JsonRpcIgnore]` (also on implemented interface methods), the name transforms, `UseSingleObjectParameterDeserialization`, and `ClientRequiresNamedArguments` (both give `paramStructure: by-name`). `[OpenRpcMethod("name")]` is not used for the name, since StreamJsonRpc does not read it.

StreamJsonRpc can dispatch CLR overloads under one name; OpenRPC allows one method per name. Give overloads distinct `[JsonRpcMethod]` names, or describe the shared name once with `AddMethod(...)` and leave the overloaded target out.

## rpc.discover

The specification reserves `rpc.discover` for returning the document. With StreamJsonRpc, `AddOpenRpcDiscovery` adds it. Otherwise add a method to the target:

```csharp
public sealed class Calculator(IServiceProvider services)
{
    [OpenRpcMethod("rpc.discover")]
    public Task<JsonNode> DiscoverAsync(CancellationToken cancellationToken) =>
        services.GetOpenRpcDiscoveryDocumentAsync(cancellationToken: cancellationToken);

    public int Add(int a, int b) => a + b;
}
```

It returns the same document `MapOpenRpc()` serves.

## Serving and build-time generation

- `MapOpenRpc()` serves every registered document at `/openrpc/{documentName}.json`; a pattern ending in `.yaml` serves YAML. Responses carry an `ETag`.
- An invalid document, such as two methods with the same name, is answered with a `500` problem response, and `IOpenRpcDocumentProvider.GetOpenRpcDocumentAsync()` throws `OpenRpcDocumentValidationException` listing every error.
- With `Microsoft.Extensions.ApiDescription.Server` configured (see the `asyncapi` skill), `dotnet getdocument` writes the OpenRPC documents next to the OpenAPI, AsyncAPI, and Arazzo ones. `BuildTimeDocumentName` changes the file name.
- The API catalog and the MCP server list OpenRPC documents with the others.

## Verify

1. Request `/openrpc/<name>.json` and check that it returns a document, not a `500` problem response.
2. Compare method and param names with what the server accepts: call a method by the documented name.
3. `dotnet openrpc validate --file <path> --strict`.
4. For a change to an existing API, `dotnet openrpc diff --base old.json --head new.json --fail-on-breaking`.

## Troubleshooting

- `500` from `MapOpenRpc()`, or `OpenRpcDocumentValidationException`: read the listed errors; duplicate method names usually come from overloads.
- Calls fail with "method not found" although the document lists the method: the document's names differ from the dispatcher's. Use the same name transform on both sides, or the StreamJsonRpc package.
- Schemas show PascalCase or numbers as strings that the server does not send: `SerializerOptions` differs from the server's.
- A method missing: it is static, excluded, an accessor, or not public.
