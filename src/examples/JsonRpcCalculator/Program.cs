using System.Text.Json;
using System.Text.Json.Serialization;
using Bielu.AspNetCore.ApiCatalog;
using Bielu.AspNetCore.OpenRpc.Extensions;
using Bielu.AspNetCore.OpenRpc.Scalar;
using Bielu.AspNetCore.OpenRpc.StreamJsonRpc;
using JsonRpcCalculator;
using Scalar.AspNetCore;
using StreamJsonRpc;

var builder = WebApplication.CreateBuilder(args);

// The same target options describe the methods and expose them, so the document names them as the server dispatches them.
var targetOptions = new JsonRpcTargetOptions
{
    MethodNameTransform = CommonMethodNameTransforms.CamelCase,
    ParameterNameTransform = CommonMethodNameTransforms.CamelCase,
};

// The same serializer options write the results and describe them, so a result carries the property names its schema
// gives (camelCase). StreamJsonRpc's default formatter would write the CLR names (Count, Mean) instead.
var serializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) { NumberHandling = JsonNumberHandling.Strict };

builder.Services.AddOpenRpc(options =>
{
    options.SerializerOptions = serializerOptions;
    options
        .WithInfo("Calculator", "1.0.0", "A calculator served over JSON-RPC on a WebSocket.")
        .AddServer("ws://localhost:5280/rpc", "local")
        .AddStreamJsonRpcTarget<Calculator>(targetOptions);
});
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
    // A copy, since the formatter adds its own converters to the options it is given.
    var formatter = new SystemTextJsonFormatter { JsonSerializerOptions = new JsonSerializerOptions(serializerOptions) };
    using var jsonRpc = new JsonRpc(new WebSocketMessageHandler(socket, formatter));
    jsonRpc.AddLocalRpcTarget(new Calculator(), targetOptions);
    jsonRpc.AddOpenRpcDiscovery(app.Services);
    jsonRpc.StartListening();
    await jsonRpc.Completion;
});

app.MapOpenRpc();    // GET /openrpc/v1.json
app.MapApiCatalog(); // GET /.well-known/api-catalog, listing the OpenRPC document

// The document in the Scalar API Reference at /scalar: a page per method, the components, and a Try it console
// that calls the methods on the ws:// server the document lists.
app.MapScalarOpenRpcAssets(); // GET /bielu/scalar/openrpc/plugin.js
app.MapScalarApiReference(options => options
    .AddOpenRpcDocument("v1", "Calculator")
    .WithOpenRpc());

app.Run();

/// <summary>The entry point, visible to the tests that host this app.</summary>
public partial class Program;
