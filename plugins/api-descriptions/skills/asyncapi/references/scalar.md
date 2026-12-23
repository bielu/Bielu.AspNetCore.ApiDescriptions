# Scalar: render, consoles, and mocking

Scalar renders AsyncAPI documents. The Bielu consoles add live interaction for SignalR, gRPC and Kafka, and `@scalar/mock-server` serves some channels without the application. For Scalar options not covered here, follow Scalar's `scalar-api-reference` and `scalar-mock-server` skills.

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
- The gRPC console needs gRPC-Web enabled on the services it calls, and serves protobuf descriptors from the application. When the Scalar page and the service are on different origins, the service needs a CORS policy that allows the page's origin and exposes `Grpc-Status`, `Grpc-Message`, `Grpc-Encoding` and `Grpc-Accept-Encoding`; `MapScalarGrpcAssets()` adds none.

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

## Verify in Scalar

- Channels, operations, and messages appear, and search finds a known message.
- With a console, it lists the expected hub, service, or connection before you invoke anything.

## Troubleshooting

- A console does not appear: check that the matching `MapScalar*Assets()` call runs, and that a Content Security Policy does not block the plugin script.
- The mock returns `404` for a channel: check the server protocol against the table above. On `http`, a channel with only `send` operations is not served either.
