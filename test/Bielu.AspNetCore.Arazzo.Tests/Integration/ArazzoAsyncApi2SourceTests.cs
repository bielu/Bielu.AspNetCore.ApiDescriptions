using System.Text.Json.Nodes;
using Bielu.Arazzo.Models;
using Bielu.AspNetCore.Arazzo.Extensions;
using Bielu.AspNetCore.Arazzo.Validation;
using Bielu.AspNetCore.AsyncApi.Extensions;
using ByteBard.AsyncAPI;
using ByteBard.AsyncAPI.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.Arazzo.Tests.Integration;

/// <summary>
/// Startup validation of channel pointers into a self-wired AsyncAPI 2.x source: the pointer names a key of the
/// document as served, which is the channel's address, not the id ByteBard's model keys the channel by.
/// </summary>
public class ArazzoAsyncApi2SourceTests
{
    private const string ModelId = "ordersidshipped";
    private const string Address = "orders/{id}/shipped";

    [Fact]
    public async Task Startup_AsyncApi2PointerToTheWrittenAddress_ServesThatKey()
    {
        // Arrange
        await using var app = BuildApp(Address);

        // Act
        await app.StartAsync();
        using var client = app.GetTestClient();
        var source = JsonNode.Parse(await client.GetStringAsync("/asyncapi/v1.json"))!;

        // Assert
        var channels = source["channels"]!.AsObject();
        channels.ContainsKey(Address).ShouldBeTrue();
        channels.ContainsKey(ModelId).ShouldBeFalse();
    }

    [Fact]
    public async Task Startup_AsyncApi2PointerToTheModelId_Throws()
    {
        // Arrange: the served document has no channel keyed by the model id.
        await using var app = BuildApp(ModelId);

        // Act
        var exception = await Should.ThrowAsync<ArazzoStartupValidationException>(() => app.StartAsync());

        // Assert
        exception.Message.ShouldContain(ModelId);
    }

    private static WebApplication BuildApp(string channelPath)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAsyncApi("v1", options =>
        {
            options.AsyncApiVersion = AsyncApiVersion.AsyncApi2_0;
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Channels[ModelId] = new AsyncApiChannel { Address = Address };
                return Task.CompletedTask;
            });
        });
        builder.Services.AddArazzo(options =>
        {
            options.AddAsyncApiSource("events", "v1");
            options.AddWorkflow("w", workflow => workflow.Step("s", step => step.Channel("events", channelPath, ArazzoStepAction.Send)));
        });
        var app = builder.Build();
        app.MapAsyncApi();
        app.MapArazzo();
        return app;
    }
}
