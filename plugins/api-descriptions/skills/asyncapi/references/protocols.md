# Protocols and bindings

A server's `protocol` says how clients reach it; bindings add protocol-specific detail to servers, channels, operations, and messages. Register a binding under a key in `AddAsyncApi`, then point at the key from the attribute with `BindingsRef`.

## SignalR

```bash
dotnet add package Bielu.AspNetCore.AsyncApi.Extensions.Protocols.SignalR
```

```csharp
builder.Services.AddAsyncApi(options =>
{
    options.AddServer("signalr", "localhost:5000", SignalRProtocol.ProtocolName, pathName: null, server => { });

    options.AddChannelBinding("chatHub", new SignalRChannelBinding
    {
        Hub = "/chatHub",
        Transports = { SignalRProtocol.Transports.WebSockets, SignalRProtocol.Transports.LongPolling },
        // List only the hub protocols the app enables: add MessagePack here only with AddMessagePackProtocol().
        Protocols = { SignalRProtocol.HubProtocols.Json },
    });

    options.AddOperationBinding("sendMessage", new SignalROperationBinding
    {
        Target = "SendMessage",
        Direction = SignalRProtocol.Directions.ClientToServer,
        CallType = SignalRProtocol.CallTypes.Invocation,
    });
});
```

```csharp
[AsyncApi]
[Channel("chatHub", BindingsRef = "chatHub", Servers = ["signalr"])]
public class ChatHub : Hub
{
    // Clients invoke this method, so the application receives the message.
    [ReceiveOperation(typeof(ChatMessage), BindingsRef = "sendMessage")]
    public Task SendMessage(ChatMessage message) => Clients.All.SendAsync("ReceiveMessage", message);
}
```

A channel without `Servers` is available on every server in the document. When a document has servers of several protocols, such as a Kafka broker and a SignalR hub, give each channel the servers it is really on.

Hub methods that clients invoke are `[ReceiveOperation]`. Methods the server calls on clients (a strongly typed `IChatClient` interface) are `[SendOperation]`. Declare the server with the `signalr` protocol even though SignalR usually runs over WebSockets: tools that speak raw WebSocket cannot complete the SignalR handshake.

## gRPC

```bash
dotnet add package Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Grpc
```

```csharp
builder.Services.AddAsyncApi(options =>
{
    options.AddServer("grpc", "localhost:5001", GrpcProtocol.ProtocolName, pathName: null, server => { });
    options.AddGrpcChannelBinding("greeter", b => b.Service = "Greeter");
    options.AddGrpcOperationBinding("sayHello", b => b.Method = "SayHello");
});
```

Pair it with `Bielu.AspNetCore.AsyncApi.Protobuf` to describe the payloads by their `.proto` source; see [payloads](payloads.md).

## Server-Sent Events

```bash
dotnet add package Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Sse
```

```csharp
builder.Services.AddAsyncApi(options =>
{
    options.AddSseChannelBinding("events", b =>
    {
        b.Path = "/events";
        b.Method = SseProtocol.Methods.Get;
    });

    options.AddSseOperationBinding("onPriceUpdate", b => b.Direction = SseProtocol.Directions.ServerToClient);
});
```

Bindings: `SseChannelBinding` (`Path`, `Method`, `ContentType` defaulting to `text/event-stream`, `Query`, `Headers`), `SseOperationBinding` (`Method`, `Direction` defaulting to `serverToClient`), `SseMessageBinding` (`Event`, `Id`, `Retry`), `SseServerBinding` (`Retry`, `Heartbeat`). A stream the application emits is a `[SendOperation]`.

## WebRTC

```bash
dotnet add package Bielu.AspNetCore.AsyncApi.Extensions.Protocols.WebRtc
```

```csharp
builder.Services.AddAsyncApi(options =>
{
    options.AddServer("webrtc", "signal.example.com", "webrtc");

    options.AddWebRtcChannelBinding("chat", b =>
    {
        b.ChannelType = WebRtcProtocol.ChannelTypes.DataChannel;
        b.Label = "chat";
        b.Ordered = true;
    });

    options.AddWebRtcOperationBinding("sendOffer", b =>
    {
        b.SignalingType = WebRtcSignalingType.Offer;
        b.Direction = WebRtcProtocol.Directions.ClientToServer;
    });
});
```

## Message brokers

Kafka, AMQP, MQTT, HTTP, WebSockets, Pulsar, SNS, SQS, JMS, IBM MQ, Solace, NATS, and other bindings come from `ByteBard.AsyncAPI.NET.Bindings`, which the core package does not reference:

```bash
dotnet add package ByteBard.AsyncAPI.NET.Bindings
```

```csharp
using Bielu.AspNetCore.AsyncApi.Extensions;
using ByteBard.AsyncAPI.Bindings.Kafka;
using ByteBard.AsyncAPI.Models;

builder.Services.AddAsyncApi(options =>
{
    options.AddServer("broker", "localhost:9092", "kafka");
    options.AddServerBinding("broker", new KafkaServerBinding { SchemaRegistryVendor = "confluent" });
    options.AddChannelBinding("orders", new KafkaChannelBinding { Topic = "orders", Partitions = 3 });
    options.AddOperationBinding("publishOrder", new KafkaOperationBinding
    {
        GroupId = new AsyncApiJsonSchema { Type = SchemaType.String },
    });
    options.AddMessageBinding("orderPlaced", new KafkaMessageBinding { SchemaLookupStrategy = "TopicIdStrategy" });
});
```

If the application routes messages with Wolverine, prefer `Bielu.AspNetCore.AsyncApi.Wolverine`, which reads topics and queues from the routing itself; see [documents](documents.md).

Use the protocol names the AsyncAPI specification defines (`kafka`, `amqp`, `mqtt`, `ws`, `http`, and so on), so that tools recognize them. Protocol-specific details are in the documentation: <https://apidescriptions.bielu.pl/articles/protocols-broker-bindings.html>.
