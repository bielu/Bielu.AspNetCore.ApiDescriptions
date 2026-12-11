using System.Net;
using System.Text.Json.Nodes;
using Bielu.OpenRpc.Readers;
using Bielu.OpenRpc.Validation;
using JsonRpcCalculator;
using Microsoft.AspNetCore.Mvc.Testing;
using Newtonsoft.Json.Linq;
using Shouldly;
using StreamJsonRpc;
using Xunit;

namespace Bielu.AspNetCore.OpenRpc.StreamJsonRpc.Tests;

/// <summary>Runs the JsonRpcCalculator example and calls it the way its OpenRPC document says to.</summary>
public sealed class JsonRpcCalculatorExampleTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private readonly WebApplicationFactory<Program> _factory;
    private JsonRpc _client = null!;

    public JsonRpcCalculatorExampleTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync()
    {
        var socket = await _factory.Server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/rpc"), CancellationToken.None);
        _client = new JsonRpc(new WebSocketMessageHandler(socket));
        _client.StartListening();
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Document_IsValidAndDescribesTheExposedMethods()
    {
        // Act
        var json = await _factory.CreateClient().GetStringAsync("/openrpc/v1.json");

        // Assert
        var read = OpenRpcStringReader.Read(json);
        read.Diagnostics.ShouldBeEmpty();
        var document = read.Document!;
        OpenRpcValidator.Validate(document).ShouldBeEmpty();
        document.Methods.Select(m => m.Value!.Name).ShouldBe(["add", "subtract", "divide", "summarize", "calc.version"]);
        var summarize = document.Methods.Single(m => m.Value!.Name == "summarize").Value!;
        summarize.Params.Select(p => (p.Value!.Name, p.Value.Required)).ShouldBe([("values", (bool?)true), ("decimals", null)]);
    }

    [Fact]
    public async Task Methods_AnswerUnderTheirDocumentedNames()
    {
        // Act
        var sum = await _client.InvokeAsync<double>("add", 2, 3);
        var statistics = await _client.InvokeWithParameterObjectAsync<Statistics>("summarize", new { values = new[] { 1.0, 2.0, 4.0 } });
        var version = await _client.InvokeAsync<string>("calc.version");

        // Assert
        sum.ShouldBe(5);
        statistics.ShouldBe(new Statistics(3, 1, 4, 2.33));
        version.ShouldBe("1.0.0");
    }

    [Fact]
    public async Task Summarize_ResultUsesThePropertyNamesOfItsSchema()
    {
        // Arrange
        var document = JsonNode.Parse(await _factory.CreateClient().GetStringAsync("/openrpc/v1.json"))!;
        var result = document["methods"]!.AsArray().Single(m => (string?)m!["name"] == "summarize")!["result"]!["schema"]!;
        var schema = result["$ref"] is { } reference
            ? document["components"]!["schemas"]![((string)reference!).Split('/')[^1]]!
            : result;
        var documented = schema["properties"]!.AsObject().Select(p => p.Key).ToList();

        // Act
        var raw = await _client.InvokeWithParameterObjectAsync<JObject>("summarize", new { values = new[] { 1.0, 2.0, 4.0 } });

        // Assert
        documented.ShouldBe(["count", "min", "max", "mean"], ignoreOrder: true);
        raw.Properties().Select(p => p.Name).ShouldBe(documented, ignoreOrder: true);
        raw["mean"]!.Value<double>().ShouldBe(2.33);
    }

    [Fact]
    public async Task Divide_ByZero_ReturnsTheDocumentedError()
    {
        // Act
        var exception = await Should.ThrowAsync<RemoteInvocationException>(() => _client.InvokeAsync<double>("divide", 1, 0));

        // Assert
        exception.ErrorCode.ShouldBe(Calculator.DivisionByZero);
    }

    [Fact]
    public async Task IgnoredMethod_IsNotExposed()
    {
        await Should.ThrowAsync<RemoteMethodNotFoundException>(() => _client.InvokeAsync("reset"));
    }

    [Fact]
    public async Task RpcDiscover_ReturnsTheServedDocument()
    {
        // Arrange
        var served = JsonNode.Parse(await _factory.CreateClient().GetStringAsync("/openrpc/v1.json"));

        // Act
        var discovered = await _client.InvokeAsync<JToken>("rpc.discover");

        // Assert
        JsonNode.DeepEquals(JsonNode.Parse(discovered.ToString()), served).ShouldBeTrue();
    }

    [Fact]
    public async Task ApiCatalog_ListsTheOpenRpcDocument()
    {
        // Act
        var catalog = await _factory.CreateClient().GetStringAsync("/.well-known/api-catalog");

        // Assert
        catalog.ShouldContain("/openrpc/v1.json");
    }

    [Fact]
    public async Task Scalar_ListsTheOpenRpcDocumentAndLoadsThePlugin()
    {
        // Arrange
        var client = _factory.CreateClient();

        // Act
        var html = await client.GetStringAsync("/scalar/");
        var plugin = await client.GetAsync("/bielu/scalar/openrpc/plugin.js");

        // Assert
        html.ShouldContain("\"url\":\"openrpc/v1.json\"");
        html.ShouldContain("Calculator");
        html.ShouldContain("<script src=\"/bielu/scalar/openrpc/plugin.js\"></script>");
        plugin.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await plugin.Content.ReadAsStringAsync()).ShouldContain("bielu-openrpc-document");
    }

    [Fact]
    public async Task Rpc_WithoutWebSocket_IsRejected()
    {
        // Act
        var response = await _factory.CreateClient().GetAsync("/rpc");

        // Assert
        ((int)response.StatusCode).ShouldBe(400);
    }
}
