using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Scalar.AspNetCore;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.Arazzo.Scalar.Runner.Tests.Integration;

public class ScalarArazzoRunnerAssetsEndpointTests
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

    [Theory]
    [InlineData(null, "/bielu/scalar/arazzo-runner/plugin.js")]
    [InlineData("/docs/runner/", "/docs/runner/plugin.js")]
    public async Task MapScalarArazzoRunnerAssets_Path_ServesTheEmbeddedBundleThere(string? path, string url)
    {
        // Arrange
        await using var app = await StartAsync(endpoints =>
            _ = path is null ? endpoints.MapScalarArazzoRunnerAssets() : endpoints.MapScalarArazzoRunnerAssets(path));

        // Act
        var response = await app.GetTestClient().GetAsync(url);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/javascript");
        var body = await response.Content.ReadAsStringAsync();
        // The tags of the two elements it contributes are stable markers.
        body.ShouldContain("bielu-arazzo-runner");
        body.ShouldContain("bielu-arazzo-authentication");
    }

    [Fact]
    public async Task ScalarPage_WithArazzoRunner_LoadsThePlugin()
    {
        // Arrange
        await using var app = await StartAsync(endpoints =>
            endpoints.MapScalarApiReference(options => options.WithArazzoRunner()));

        // Act
        var html = await app.GetTestClient().GetStringAsync("/scalar/");

        // Assert
        html.ShouldContain("<script src=\"/bielu/scalar/arazzo-runner/plugin.js\"></script>");
    }

    [Fact]
    public async Task ScalarPage_WithTheDocumentedSetup_NeedsNoOtherPackage()
    {
        // Arrange: this project only references the runner, as an app that installs it does.
        await using var app = await StartAsync(endpoints =>
        {
            endpoints.MapScalarArazzoAssets();
            endpoints.MapScalarArazzoRunnerAssets();
            endpoints.MapScalarApiReference(options => options
                .AddDocument("v1", "Shop")
                .AddArazzoDocument("v1", "Workflows")
                .WithArazzo()
                .WithArazzoRunner());
        });
        var client = app.GetTestClient();

        // Act
        var html = await client.GetStringAsync("/scalar/");
        var view = await client.GetAsync("/bielu/scalar/arazzo/plugin.js");

        // Assert
        html.ShouldContain("/bielu/scalar/arazzo/plugin.js");
        html.ShouldContain("/bielu/scalar/arazzo-runner/plugin.js");
        view.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public void MapScalarArazzoRunnerAssets_NullEndpoints_Throws()
    {
        // Arrange
        IEndpointRouteBuilder endpoints = null!;

        // Act / Assert
        Should.Throw<ArgumentNullException>(() => endpoints.MapScalarArazzoRunnerAssets());
    }
}
