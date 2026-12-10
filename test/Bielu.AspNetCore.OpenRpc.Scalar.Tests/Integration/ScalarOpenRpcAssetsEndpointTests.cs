using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Scalar.AspNetCore;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.OpenRpc.Scalar.Tests.Integration;

public class ScalarOpenRpcAssetsEndpointTests
{
    private static async Task<WebApplication> StartAsync(Action<WebApplication> map)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var app = builder.Build();
        map(app);
        await app.StartAsync();
        return app;
    }

    [Fact]
    public async Task MapScalarOpenRpcAssets_DefaultPath_ServesTheEmbeddedBundle()
    {
        // Arrange
        await using var app = await StartAsync(endpoints => endpoints.MapScalarOpenRpcAssets());
        var client = app.GetTestClient();

        // Act
        var response = await client.GetAsync("/bielu/scalar/openrpc/plugin.js");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/javascript");
        var body = await response.Content.ReadAsStringAsync();
        // The bundle registers the document element; its tag is a stable marker.
        body.ShouldContain("bielu-openrpc-document");
    }

    [Fact]
    public async Task MapScalarOpenRpcAssets_CustomPath_ServesTheBundleThere()
    {
        // Arrange
        await using var app = await StartAsync(endpoints => endpoints.MapScalarOpenRpcAssets("/docs/openrpc/"));
        var client = app.GetTestClient();

        // Act
        var response = await client.GetAsync("/docs/openrpc/plugin.js");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ScalarPage_WithOpenRpcDocument_ListsTheDocumentAndLoadsThePlugin()
    {
        // Arrange
        await using var app = await StartAsync(endpoints => endpoints.MapScalarApiReference(options => options
            .AddOpenRpcDocument(title: "Calculator")
            .WithOpenRpc()));
        var client = app.GetTestClient();

        // Act
        var html = await client.GetStringAsync("/scalar/");

        // Assert
        // Scalar writes source URLs relative to the app base and makes them absolute in the browser.
        html.ShouldContain("\"url\":\"openrpc/v1.json\"");
        html.ShouldContain("Calculator");
        html.ShouldContain("<script src=\"/bielu/scalar/openrpc/plugin.js\"></script>");
    }

    [Fact]
    public async Task ScalarPage_CustomRoutePattern_UsesIt()
    {
        // Arrange
        await using var app = await StartAsync(endpoints => endpoints.MapScalarApiReference(options => options
            .AddOpenRpcDocument("legacy", routePattern: "/rpc/{documentName}.openrpc.json", isDefault: true)));
        var client = app.GetTestClient();

        // Act
        var html = await client.GetStringAsync("/scalar/");

        // Assert
        html.ShouldContain("\"url\":\"rpc/legacy.openrpc.json\"");
    }

    [Fact]
    public void MapScalarOpenRpcAssets_NullEndpoints_Throws()
    {
        // Arrange
        IEndpointRouteBuilder endpoints = null!;

        // Act / Assert
        Should.Throw<ArgumentNullException>(() => endpoints.MapScalarOpenRpcAssets());
    }
}
