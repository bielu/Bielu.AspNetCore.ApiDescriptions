---
name: bielu-asyncapi
description: Generate AsyncAPI documents from ASP.NET Core with Bielu.AspNetCore.AsyncApi, show them in Scalar, and exercise them with the Bielu Scalar consoles (SignalR, gRPC, Kafka broker) or @scalar/mock-server. Use when an application references Bielu.AspNetCore.AsyncApi or Bielu.AspNetCore.AsyncApi.Scalar.*, uses @bielu/scalar-signalr, @bielu/scalar-grpc or @bielu/scalar-broker, or needs an AsyncAPI document for SignalR hubs, gRPC services, SSE, WebSocket, or message-broker channels in .NET. Use Scalar's own skills (scalar-api-reference, scalar-mock-server) for generic Scalar configuration.
---

# Bielu AsyncAPI for ASP.NET Core

`Bielu.AspNetCore.AsyncApi` generates AsyncAPI documents from ASP.NET Core code, the way `Microsoft.AspNetCore.OpenApi` does for OpenAPI. Scalar renders them; the Bielu console plugins and `@scalar/mock-server` exercise them.

This skill covers what is specific to these packages and where they meet Scalar. For Scalar options that are not listed here, follow Scalar's `scalar-api-reference` and `scalar-mock-server` skills.

Documentation: <https://apidescriptions.bielu.pl>. Source: <https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions>.

## Generate the document

Reuse an existing `AddAsyncApi` registration if the application has one. Otherwise:

```bash
dotnet add package Bielu.AspNetCore.AsyncApi
```

```csharp
builder.Services.AddAsyncApi(options =>
{
    options.AddServer("websocket", "localhost:5000", "ws", pathName: null, server => { });
});

app.MapAsyncApi(); // GET /asyncapi/v1.json
```

Annotate the classes that send or receive messages:

```csharp
[AsyncApi]
[Channel("orders/created")]
public class OrderEvents
{
    [SendOperation(typeof(OrderCreated), "OrderCreated", Summary = "Emitted when an order is placed.")]
    public Task Publish(OrderCreated message) => Task.CompletedTask; // your publishing code
}
```

Rules:

- `[SendOperation]` and `[ReceiveOperation]` are from the application's point of view: `send` means this application sends the message, `receive` means it receives it. For a SignalR hub, methods clients invoke are `[ReceiveOperation]`, and methods on the client interface (`IChatClient`) are `[SendOperation]`. Ask about direction the code does not show instead of guessing.
- `AddAsyncApi("name", ...)` serves `/asyncapi/name.json`. Without a name the document is `v1`. Use the name the application registered in every URL you configure.
- The document declares AsyncAPI `3.1.0` by default. `AsyncApiVersion.AsyncApi2_0` emits `2.6.0`; keep the default unless a consumer requires 2.x.
- Add the protocol package for the transport the application uses: `Bielu.AspNetCore.AsyncApi.Extensions.Protocols.SignalR`, `.Grpc`, `.Sse` or `.WebRtc`. Broker bindings (Kafka, MQTT, AMQP and others) need `ByteBard.AsyncAPI.NET.Bindings`, which the core package does not reference.
- Payloads default to JSON Schema. `Bielu.AspNetCore.AsyncApi.Avro`, `.Protobuf` and `.OpenApiSchema` change the payload `schemaFormat`; add them only when a consumer expects that format.
- When the application also calls `AddOpenApi()`, call it before `AddAsyncApi()`. The `BASYNC010` analyzer warns otherwise.

## Show it in Scalar

`Scalar.AspNetCore` registers the URL; this library generates the document at that URL. Both use `/asyncapi/{documentName}.json`:

```csharp
app.MapAsyncApi();
app.MapScalarApiReference(options =>
{
    options.AddAsyncApiDocument("v1", "Orders", "/asyncapi/v1.json");
});
```

The Aspire console packages register their plugin through `PluginUrls`, which needs `Scalar.Aspire` 0.11.12 or later (`Scalar.AspNetCore` 2.16.17 or later carries it too).

## Live consoles

Scalar renders AsyncAPI but does not connect to servers. The Bielu consoles add that for specific protocols:

| Protocol | NuGet package | npm plugin | Wiring |
| --- | --- | --- | --- |
| SignalR | `Bielu.AspNetCore.AsyncApi.Scalar.SignalR` | `@bielu/scalar-signalr` | `app.MapScalarSignalRAssets()` and `options.WithSignalRClient()` |
| gRPC (gRPC-Web) | `Bielu.AspNetCore.AsyncApi.Scalar.Grpc` | `@bielu/scalar-grpc` | `app.UseGrpcWeb(...)`, `app.MapScalarGrpcAssets()` and `options.WithGrpcClient()` |
| Kafka (MQTT/AMQP drivers not shipped yet) | `Bielu.AspNetCore.AsyncApi.Scalar.Broker` + `.Broker.Kafka` | `@bielu/scalar-broker` | `AddScalarBrokerBridge(...)`, `app.MapScalarBrokerAssets()` and `options.WithBrokerClient()` |

Aspire companions: `Bielu.AspNetCore.AsyncApi.Scalar.SignalR.Aspire` and `.Grpc.Aspire`, used as `builder.AddScalar("scalar").WithSignalRClient().WithGrpcClient()`. The broker console has no Aspire companion: a plugin loaded from a CDN would have no bridge to call.

Before installing a console, tell the user:

- The packages are published by Arkadiusz Biel (`bielu`) under the MIT license, from <https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions>. They are listed under Scalar's Community Plugins and are not delivered, reviewed, or supported by Scalar. Report issues to this repository, not to Scalar.
- The npm packages declare no `@scalar/api-reference` peer range. Say that compatibility with the installed Scalar version is not declared, and check the console in the rendered reference.
- Look up the current version with `npm view @bielu/scalar-<name> version` instead of using a remembered one. When a plugin is loaded by URL (`PluginUrls`, or the Aspire `pluginUrl` parameter), pin that exact version and point at `dist/scalar-plugin.mjs`.
- The broker console mounts a server-side bridge that can publish to the broker. Protect it: `MapScalarBrokerAssets()` returns a convention builder, so add `.RequireAuthorization(...)`. Do not expose it in production without the user's decision.
- The gRPC console needs gRPC-Web enabled on the services it calls, and serves protobuf descriptors from the application.

## Mock with @scalar/mock-server

`@scalar/mock-server` reads the generated document. Get it from the running application (`/asyncapi/v1.json`) or from build-time generation (`dotnet getdocument` writes `<Project>.json`, or `<Project>_<name>.json` for other documents; see the build-time guide). What the mock does with this library's output (checked with `@scalar/mock-server` 0.22.3):

- It treats `receive` as "the client receives": on a WebSocket connection it pushes each `receive` operation's message, and it answers inbound frames with a `send` operation's message. That is the reverse of this library's convention, so the mock pushes what the real application would receive. For an `http` server, a `receive` operation that the application handles as an incoming request is mocked as an SSE `GET` stream. Do not change the attributes or the document's `action` values to suit the mock; tell the user how the directions differ.
- It serves only `ws`, `wss`, `sse`, and `http`/`https` channels. Channels whose servers use `signalr`, `grpc`, `kafka`, `mqtt` or `amqp` are not served: the mock logs `no transport for channel` and returns `404`.
- A SignalR hub is not a plain WebSocket. Even when its server is declared as `ws`, a SignalR client cannot complete its handshake against the mock. Test hubs with the SignalR console against the real application.
- Server→client streams usually get nothing. A correctly annotated stream is a `send` operation, and the mock only streams `receive` operations: a send-only channel on an `sse` server returns an empty stream, and on an `http` server it is not served (`404`). Mocking such a stream means a hand-edited copy of the document with the actions flipped; keep that copy out of the application and say why it exists.
- Scalar reports that the mock does not upgrade AsyncAPI 2.x and fails at startup on 2.6 documents. Keep the default 3.1.0 output, or upgrade first with `npx @scalar/cli document upgrade`.
- Mock messages are generated from JSON Schema payloads. Payloads in Avro, Protobuf or OpenAPI Schema format have not been checked; if they produce no useful messages, add message `examples`.

Pick the tool by protocol:

| Server protocol | Use |
| --- | --- |
| `ws`, `wss` (not SignalR) | `@scalar/mock-server`, keeping the reversed directions in mind, or the real application |
| `sse`, `http` | The real application; `@scalar/mock-server` only with the edited copy described above |
| `signalr` | SignalR console against the real hub |
| `grpc` | gRPC console against the real service |
| `kafka` | Broker console with the Kafka driver, against a real or containerized broker |
| `mqtt`, `amqp` | No console driver yet; a custom `MockTransport` for `@scalar/mock-server`, or a real broker |

## Verify

1. Request the document URL and check that it returns AsyncAPI JSON, not an error or a login page.
2. Validate it: `dotnet asyncapi validate <file>` (tool `Bielu.AspNetCore.AsyncApi.Cli`) or `npx @scalar/cli document validate <file>`.
3. In Scalar, check that channels, operations, and messages appear and that search finds a known message.
4. With a console, check that it lists the expected hub, service, or connection before invoking anything.

## Troubleshooting

- `No AsyncApi document with the name 'v1' was found.`: the application registered a named document (`AddAsyncApi("events", ...)`). Use `/asyncapi/events.json`, and the same name in `AddAsyncApiDocument`.
- A channel or operation is missing: check that the class has `[AsyncApi]` and a `[Channel]`. A class in a separate library is found only when that library references `Bielu.AspNetCore.AsyncApi.Attributes` and the application references the library.
- Build-time generation writes only the OpenAPI document: `AddOpenApi()` is called after `AddAsyncApi()`; move it before.
- A console does not appear: check that the matching `MapScalar*Assets()` call runs, and that a Content Security Policy does not block the plugin script.
- The mock returns `404` for a channel: check the server protocol against the table above. On `http`, a channel with only `send` operations is not served either.
