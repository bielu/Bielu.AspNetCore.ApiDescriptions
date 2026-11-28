using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Scalar.AspNetCore;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.LikeC4.Scalar.Tests.Integration;

public class ScalarLikeC4AssetsEndpointTests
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
    public async Task MapScalarLikeC4Assets_ServesTheEmbeddedBundle()
    {
        // Arrange
        await using var app = await StartAsync(endpoints => endpoints.MapScalarLikeC4Assets());
        var client = app.GetTestClient();

        // Act
        var response = await client.GetAsync("/bielu/scalar/likec4/plugin.js");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/javascript");
        var body = await response.Content.ReadAsStringAsync();
        // The bundle registers the document element; its tag is a stable marker.
        body.ShouldContain("bielu-likec4-document");
    }

    [Fact]
    public async Task MapScalarLikeC4Assets_CustomPath_ServesTheBundleThere()
    {
        // Arrange
        await using var app = await StartAsync(endpoints => endpoints.MapScalarLikeC4Assets("/docs/likec4/"));
        var client = app.GetTestClient();

        // Act
        var response = await client.GetAsync("/docs/likec4/plugin.js");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ScalarPage_ListsTheLikeC4ModelAndLoadsThePlugin()
    {
        // Arrange
        await using var app = await StartAsync(endpoints => endpoints.MapScalarApiReference(options => options
            .AddLikeC4Document(title: "Architecture")
            .WithLikeC4()));
        var client = app.GetTestClient();

        // Act
        var html = await client.GetStringAsync("/scalar/");

        // Assert
        // Scalar writes source URLs relative to the app base and makes them absolute in the browser.
        html.ShouldContain("\"url\":\"architecture.likec4.json\"");
        html.ShouldContain("Architecture");
        html.ShouldContain("/bielu/scalar/likec4/plugin.js");
    }

    [Fact]
    public async Task ScalarPage_UsesACustomModelRoute()
    {
        // Arrange
        await using var app = await StartAsync(endpoints => endpoints.MapScalarApiReference(options => options
            .AddLikeC4Document("shop", routePattern: "/models/{documentName}.json", isDefault: true)));
        var client = app.GetTestClient();

        // Act
        var html = await client.GetStringAsync("/scalar/");

        // Assert
        html.ShouldContain("\"url\":\"models/shop.json\"");
    }

    [Fact]
    public void MapScalarLikeC4Assets_ThrowsForNullEndpoints()
    {
        // Arrange
        Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints = null!;

        // Act / Assert
        Should.Throw<ArgumentNullException>(() => endpoints.MapScalarLikeC4Assets());
    }
}
