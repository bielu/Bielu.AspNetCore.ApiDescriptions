# Getting Started

Generate an AsyncAPI document from a minimal ASP.NET Core app. In this example, an order service declares a
channel and the event it sends. The app serves the description at `/asyncapi/v1.json`. You can run the
example without running the MQTT broker listed in the document.

> [!TIP]
> Working with a coding agent? The `asyncapi` skill teaches Claude Code, Codex and other agents to generate AsyncAPI documents with these packages. See [Agent skills](agent-skills.md) to install it.

## Installation

Use the .NET 10 or .NET 11 SDK. The example uses `net10.0`. Pass `--framework net11.0` to `dotnet new`
if you use .NET 11. See [Supported .NET versions](supported-dotnet-versions.md) for the current matrix.

```bash
dotnet new web --name OrdersApi --framework net10.0
cd OrdersApi
dotnet add package Bielu.AspNetCore.AsyncApi
```

## Basic Configuration

Replace `Program.cs` with this complete example.

```csharp
using Bielu.AspNetCore.AsyncApi.Attributes;
using Bielu.AspNetCore.AsyncApi.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAsyncApi(options => options
    .WithInfo("Orders API", "1.0.0")
    .AddServer("broker", "localhost:1883", "mqtt"));

var app = builder.Build();

app.MapAsyncApi();
app.Run();

[AsyncApi]
public sealed class OrderEvents
{
    [Channel("orders/created", Servers = ["broker"])]
    [SendOperation(typeof(OrderCreated), OperationId = "publishOrderCreated")]
    public void PublishOrderCreated(OrderCreated message)
    {
    }
}

public sealed record OrderCreated(string OrderId);
```

## Defining your first Channel

`[AsyncApi]` marks the class for discovery. `[Channel]` sets the address, and `[SendOperation]`
declares that this app sends an `OrderCreated` message on it. The method describes the contract.
Your application can publish the event through its existing messaging code.

## Accessing the Documentation

```bash
dotnet run --no-launch-profile -- --urls http://localhost:5050
```

Open [http://localhost:5050/asyncapi/v1.json](http://localhost:5050/asyncapi/v1.json). The document should
include the channel address `orders/created`, the `publishOrderCreated` send operation, and the
`OrderCreated` payload schema.

## Browse the document in Scalar

To add the UI, stop the app and install the Scalar integration.

```bash
dotnet add package Scalar.AspNetCore
```

Add `using Scalar.AspNetCore;` at the top of `Program.cs`. Insert this code before `app.Run();`.

```csharp
app.MapScalarApiReference(options =>
    options.AddAsyncApiDocument("v1", "Orders API", "/asyncapi/v1.json"));
```

Run the app again and open [http://localhost:5050/scalar](http://localhost:5050/scalar).

## Next steps

- [Describe more channels and messages](attributes.md)
- [Customize the generated document](configuration.md)
- [Generate a document at build time](build-time-generation.md)
- [Add an interactive Scalar console](scalar-consoles.md)
