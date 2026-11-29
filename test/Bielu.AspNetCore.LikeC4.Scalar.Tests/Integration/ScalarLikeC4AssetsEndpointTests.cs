using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.FileProviders;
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
    public async Task ScalarPage_UsesAFixedModelRouteAsItIs()
    {
        // Arrange
        await using var app = await StartAsync(endpoints => endpoints.MapScalarApiReference(options => options
            .AddLikeC4Document("payments", routePattern: "/models/payments-c4.json", isDefault: true)));
        var client = app.GetTestClient();

        // Act
        var html = await client.GetStringAsync("/scalar/");

        // Assert
        html.ShouldContain("\"url\":\"models/payments-c4.json\"");
    }

    [Fact]
    public async Task CustomPaths_ServeTheModelFromAFolderAndThePluginFromTheGivenPath()
    {
        // Arrange: the recipe in the docs, with the model in a folder outside wwwroot.
        var folder = Directory.CreateTempSubdirectory("likec4-model-");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "architecture.json"), "{\"_stage\":\"layouted\"}");
            await using var app = await StartAsync(app =>
            {
                app.UseStaticFiles(new StaticFileOptions
                {
                    FileProvider = new PhysicalFileProvider(folder.FullName),
                    RequestPath = "/docs",
                });
                app.MapScalarLikeC4Assets("/assets/likec4");
                app.MapScalarApiReference(options => options
                    .AddLikeC4Document("architecture", "Architecture", routePattern: "/docs/{documentName}.json")
                    .WithLikeC4("/assets/likec4"));
            });
            var client = app.GetTestClient();

            // Act
            var html = await client.GetStringAsync("/scalar/");
            var model = await client.GetStringAsync("/docs/architecture.json");
            var plugin = await client.GetAsync("/assets/likec4/plugin.js");

            // Assert
            html.ShouldContain("\"url\":\"docs/architecture.json\"");
            html.ShouldContain("<script src=\"/assets/likec4/plugin.js\"></script>");
            model.ShouldContain("layouted");
            plugin.StatusCode.ShouldBe(HttpStatusCode.OK);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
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
