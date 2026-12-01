using Bielu.AspNetCore.ApiCatalog;
using Bielu.AspNetCore.OpenRpc.Extensions;
using Bielu.AspNetCore.OpenRpc.StreamJsonRpc;
using JsonRpcCalculator;
using StreamJsonRpc;

var builder = WebApplication.CreateBuilder(args);

// The same target options describe the methods and expose them, so the document names them as the server dispatches them.
var targetOptions = new JsonRpcTargetOptions
{
    MethodNameTransform = CommonMethodNameTransforms.CamelCase,
    ParameterNameTransform = CommonMethodNameTransforms.CamelCase,
};

builder.Services.AddOpenRpc(options => options
    .WithInfo("Calculator", "1.0.0", "A calculator served over JSON-RPC on a WebSocket.")
    .AddServer("ws://localhost:5280/rpc", "local")
    .AddStreamJsonRpcTarget<Calculator>(targetOptions));
builder.Services.AddApiCatalog();

var app = builder.Build();
app.UseWebSockets();

// One JSON-RPC connection per WebSocket.
app.Map("/rpc", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync("Connect with a WebSocket to call the calculator over JSON-RPC.");
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    using var jsonRpc = new JsonRpc(new WebSocketMessageHandler(socket));
    jsonRpc.AddLocalRpcTarget(new Calculator(), targetOptions);
    jsonRpc.AddOpenRpcDiscovery(app.Services);
    jsonRpc.StartListening();
    await jsonRpc.Completion;
});

app.MapOpenRpc();    // GET /openrpc/v1.json
app.MapApiCatalog(); // GET /.well-known/api-catalog, listing the OpenRPC document

app.Run();

/// <summary>The entry point, visible to the tests that host this app.</summary>
public partial class Program;
