# OpenRPC

[OpenRPC](https://spec.open-rpc.org/) describes [JSON-RPC 2.0](https://www.jsonrpc.org/specification) APIs, as
OpenAPI describes HTTP APIs. `Bielu.AspNetCore.OpenRpc` generates an OpenRPC document from the class a JSON-RPC server
exposes, serves it, writes it at build time, and returns it from `rpc.discover`.

```sh
dotnet add package Bielu.AspNetCore.OpenRpc
```

```csharp
builder.Services.AddOpenRpc(options => options
    .WithInfo("Calculator", "1.0.0")
    .AddServer("ws://localhost:5000/rpc")
    .AddMethods<Calculator>());

var app = builder.Build();
app.MapOpenRpc(); // /openrpc/v1.json
```

The [JsonRpcCalculator example](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/src/examples/JsonRpcCalculator)
runs a StreamJsonRpc server on a WebSocket with its OpenRPC document, `rpc.discover` and an API catalog.

To browse the document and call its methods from the browser, show it in the Scalar API Reference with
`Bielu.AspNetCore.OpenRpc.Scalar`: see [OpenRPC in Scalar](scalar-openrpc.md).

The packages underneath can also be used on their own, with no ASP.NET Core:

| Package | Use |
| --- | --- |
| `Bielu.OpenRpc.NET` | Object model, JSON and YAML writers, `OpenRpcValidator` |
| `Bielu.OpenRpc.NET.Readers` | Reads OpenRPC documents from JSON or YAML, with diagnostics |

> [!TIP]
> Working with a coding agent? The `openrpc` skill teaches Claude Code, Codex and other agents to describe JSON-RPC servers with these packages. See [Agent skills](agent-skills.md) to install it.

## Describing a target class

`AddMethods<T>()` describes every public instance method of `T`, which is how JSON-RPC libraries such as StreamJsonRpc
expose a target object:

| C# | OpenRPC |
| --- | --- |
| method name, or `[OpenRpcMethod("name")]` | `name` (pass a `nameTransform` to `AddMethods` to camelCase names) |
| parameters, except a `CancellationToken` | `params`, in order |
| a parameter with a default value | `required` left out; any other parameter is `required: true`, even one that may be `null` or is marked `[Optional]`, since a JSON-RPC server fails a call that leaves it out |
| a nullable reference type (`string?`) as a parameter or result | a schema that also allows `null`, including nullable collection items in DTO properties |
| return type, with `Task<T>`/`ValueTask<T>` unwrapped | `result` |
| `void`, `Task`, `ValueTask` | `result` with a `null` schema; with `[OpenRpcMethod(IsNotification = true)]`, no `result` |
| `[OpenRpcError(code, message)]` on the method or class | `errors` (the method's own code wins) |
| `[EndpointSummary]`, `[EndpointDescription]` or `[Description]` | `summary`, `description` |
| `[Tags]` on the method or class | `tags` |
| `[Obsolete]` | `deprecated: true` |
| `[ExcludeFromDescription]`, static methods, property accessors, `Dispose` | left out |

The attributes are ASP.NET Core's own endpoint metadata attributes, except `[OpenRpcMethod]` and `[OpenRpcError]`.

Methods described another way can be added with `AddMethod(new OpenRpcMethod { ... })`, or a source of them with
`AddMethodProvider(...)`. Methods appear in the order they were added.

## StreamJsonRpc

`Bielu.AspNetCore.OpenRpc.StreamJsonRpc` describes a [StreamJsonRpc](https://github.com/microsoft/vs-streamjsonrpc) target
by StreamJsonRpc's own rules. Pass it the `JsonRpcTargetOptions` you give `AddLocalRpcTarget`, so the document names
methods and params the way the server dispatches them:

```csharp
var targetOptions = new JsonRpcTargetOptions { MethodNameTransform = CommonMethodNameTransforms.CamelCase };

builder.Services.AddOpenRpc(options => options.AddStreamJsonRpcTarget<Calculator>(targetOptions));

// For each connection:
jsonRpc.AddLocalRpcTarget(calculator, targetOptions);
jsonRpc.AddOpenRpcDiscovery(app.Services);
```

| StreamJsonRpc | OpenRPC |
| --- | --- |
| `[JsonRpcMethod("name")]`, on the method or the interface method it implements | `name`, with `MethodNameTransform` applied |
| `[JsonRpcParameter("name")]` | the param's `name`, with `ParameterNameTransform` applied |
| `MethodNameTransform`, `ParameterNameTransform` | method and param names |
| `[JsonRpcIgnore]`, on the method or the interface method it implements | left out |
| `[OpenRpcMethod("name")]` | not used for the name, since StreamJsonRpc does not read it |
| `UseSingleObjectParameterDeserialization` | the parameter type's properties as params, `paramStructure: by-name` |
| `ClientRequiresNamedArguments` | `paramStructure: by-name` |

StreamJsonRpc can dispatch CLR overloads under one RPC name. OpenRPC requires a single method entry per name.
Use distinct `[JsonRpcMethod("name")]` values if you can change the wire names. To keep a shared wire name,
use a custom method provider or `AddMethod(...)` to describe it once and omit the overloaded target from automatic
registration.

`AddOpenRpcDiscovery()` answers `rpc.discover` with the document `MapOpenRpc()` serves, under any of StreamJsonRpc's
formatters. Two kinds of number can't be carried exactly as numbers, so they change type:

- A fraction that only `decimal` holds exactly, beyond about 17 significant digits, is written as a string by the
  MessagePack formatter. The JSON formatters write it as a number.
- A number beyond the range of `double`, such as `1e400`, or so close to zero that `double` holds only zero, such as
  `1e-400`, is returned as its JSON text in a string, under every formatter.

## Schemas

Parameter and result schemas are generated with `System.Text.Json`'s `JsonSchemaExporter`, using
`OpenRpcOptions.SerializerOptions`. Set it to the options your JSON-RPC server serializes with, so the schemas match
what it sends. Without it, the web defaults are used (camelCase names, numbers as numbers). Nullable annotations on
reflected collection parameters and results also apply to array items and dictionary values.

Every object type gets a component in `components/schemas` and is referenced from where it is used, so a type is
described once and types that contain themselves work. A collection is written inline, unless a type reaches itself
through it (`Pet.Children` being a `List<Pet>`), in which case it gets a component too. Generic types get readable
names: `Page<Pet>` is `PageOfPet`.

Under Native AOT, set `SerializerOptions` to options whose `TypeInfoResolver` is a source-generated context covering
every parameter and result type.

## Serving and build-time generation

`MapOpenRpc()` serves every registered document at `/openrpc/{documentName}.json`. A pattern ending in `.yaml` serves
YAML instead, though the specification only describes JSON. Responses carry an `ETag` and answer `If-None-Match`
with `304 Not Modified`. A document that breaks the specification, such as two methods with the same name, is answered
with a `500` problem response, and `IOpenRpcDocumentProvider.GetOpenRpcDocumentAsync()` throws an
`OpenRpcDocumentValidationException` listing every error.

`dotnet getdocument` writes each document next to the app's OpenAPI, AsyncAPI and Arazzo documents (see
[build-time generation](build-time-generation.md)). `BuildTimeDocumentName` changes its file name. The API catalog and
the MCP server list OpenRPC documents with the rest.

## rpc.discover

The specification asks a JSON-RPC server to return its OpenRPC document from a method named `rpc.discover`.
`GetOpenRpcDiscoveryDocumentAsync()` returns the same document `MapOpenRpc()` serves:

```csharp
public sealed class Calculator(IServiceProvider services)
{
    [OpenRpcMethod("rpc.discover")]
    public Task<JsonNode> DiscoverAsync(CancellationToken cancellationToken) =>
        services.GetOpenRpcDiscoveryDocumentAsync(cancellationToken: cancellationToken);

    public int Add(int a, int b) => a + b;
}
```

## Transformers

`AddDocumentTransformer(...)` changes the document on its object model before it is validated.
`AddSerializedDocumentTransformer(...)` rewrites the serialized text, after validation, and applies to the endpoint,
build-time output and `rpc.discover` alike.

## CLI

`Bielu.OpenRpc.Cli` is a .NET tool, `dotnet openrpc`, that works on document files:

```sh
dotnet tool install --global Bielu.OpenRpc.Cli

dotnet openrpc validate --file openrpc.json --strict
dotnet openrpc diff --base old.json --head new.json --fail-on-breaking
dotnet openrpc convert --file openrpc.json --output openrpc.yaml
```

`diff` reports what a client would notice: a removed method or param, a new required param, params inserted or
reordered by position, and a changed schema are breaking; new methods, new optional params and deprecation are not.
Reordering the property names in a schema's `required` array leaves validation unchanged and produces no diff.
Use it in CI against the document `dotnet getdocument` writes, to catch a breaking change before it ships.

`diff` follows `$ref`s within each document, including references to references, but does not fetch other files or
URLs. A method, param, result, error or schema behind a reference it cannot follow is not compared, and each such
reference is reported as a warning on standard error naming the document, the path and the `$ref`. With
`--fail-on-breaking` such a comparison is incomplete and the run fails (exit code 1), as it does for a breaking change;
without the flag the warnings are printed and the run succeeds. Warnings and errors go to standard error, so
`--format json` and `--format markdown` write only the report to standard output.

`diff` and `convert` refuse a document with errors, since a document read with errors is only partly there:
`diff` needs both documents to read cleanly, and `convert` also applies `validate`'s rules. Warnings do not stop
either command.
