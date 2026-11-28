using System.Reflection;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Bielu.AspNetCore.Arazzo.Scalar.Aspire;
using Bielu.AspNetCore.LikeC4.Scalar.Aspire;
using global::Scalar.Aspire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Scalar.Aspire.Tests.Unit;

/// <summary>
/// Unit tests for the <c>WithLikeC4</c> and <c>AddLikeC4Document</c> AppHost extensions. They only shape the Aspire
/// app model, so nothing is started.
/// </summary>
public class ScalarLikeC4AspireExtensionsTests
{
    private static async Task<IList<string>> GetPluginUrlsAsync(Action<IResourceBuilder<ScalarResource>> configure)
    {
        await using var builder = DistributedApplicationTestingBuilder.Create();
        var scalar = builder.AddScalarApiReference();
        configure(scalar);

        await using var provider = builder.Services.BuildServiceProvider();
        var pluginUrls = provider.GetRequiredService<IOptionsMonitor<ScalarAspireOptions>>().Get(scalar.Resource.Name).PluginUrls;
        pluginUrls.ShouldNotBeNull();
        return pluginUrls;
    }

    // Scalar.Aspire keeps the added documents in an internal list; ScalarDocument itself is public.
    private static IReadOnlyList<ScalarDocument> GetDocuments(ScalarOptions options) =>
        (List<ScalarDocument>)typeof(ScalarOptions)
            .GetProperty("Documents", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .GetValue(options)!;

    [Fact]
    public async Task WithLikeC4_Default_AddsThePinnedPluginUrl()
    {
        // Act
        var pluginUrls = await GetPluginUrlsAsync(scalar => scalar.WithLikeC4());

        // Assert
        pluginUrls.ShouldHaveSingleItem().ShouldBe(ScalarLikeC4AspireExtensions.DefaultPluginUrl);
        ScalarLikeC4AspireExtensions.DefaultPluginUrl.ShouldStartWith("https://cdn.jsdelivr.net/npm/@bielu/scalar-likec4@");
        ScalarLikeC4AspireExtensions.DefaultPluginUrl.ShouldEndWith("/dist/scalar-plugin.mjs");
    }

    [Fact]
    public async Task WithLikeC4_CustomUrl_AddsIt()
    {
        // Act
        var pluginUrls = await GetPluginUrlsAsync(scalar => scalar.WithLikeC4("https://cdn.example.com/likec4.mjs"));

        // Assert
        pluginUrls.ShouldHaveSingleItem().ShouldBe("https://cdn.example.com/likec4.mjs");
    }

    [Fact]
    public async Task WithLikeC4_WithArazzo_KeepsBothPlugins()
    {
        // Act
        var pluginUrls = await GetPluginUrlsAsync(scalar => scalar.WithArazzo().WithLikeC4());

        // Assert
        pluginUrls.ShouldBe([ScalarArazzoAspireExtensions.DefaultPluginUrl, ScalarLikeC4AspireExtensions.DefaultPluginUrl]);
    }

    [Fact]
    public async Task WithLikeC4_InvalidArguments_Throw()
    {
        // Arrange
        await using var builder = DistributedApplicationTestingBuilder.Create();
        var scalar = builder.AddScalarApiReference();

        // Act & Assert
        Should.Throw<ArgumentNullException>(() => ScalarLikeC4AspireExtensions.WithLikeC4(null!));
        Should.Throw<ArgumentException>(() => scalar.WithLikeC4(pluginUrl: ""));
    }

    [Fact]
    public void AddLikeC4Document_Defaults_AddsTheExportedModelRoute()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act
        var result = options.AddLikeC4Document();

        // Assert
        result.ShouldBeSameAs(options);
        var document = GetDocuments(options).ShouldHaveSingleItem();
        document.Name.ShouldBe("architecture");
        document.Title.ShouldBeNull();
        document.RoutePattern.ShouldBe("/{documentName}.likec4.json");
        document.IsDefault.ShouldBeFalse();
    }

    [Fact]
    public void AddLikeC4Document_NextToOpenApi_AddsASecondSource()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act
        options
            .AddDocument("v1")
            .AddLikeC4Document("shop", "Architecture", "/models/{documentName}.json", isDefault: true);

        // Assert
        var documents = GetDocuments(options);
        documents.Count.ShouldBe(2);
        var likeC4 = documents[1];
        likeC4.Name.ShouldBe("shop");
        likeC4.Title.ShouldBe("Architecture");
        likeC4.RoutePattern.ShouldBe("/models/{documentName}.json");
        likeC4.IsDefault.ShouldBeTrue();
    }

    [Theory]
    [InlineData("", "/{documentName}.likec4.json")]
    [InlineData("architecture", "")]
    public void AddLikeC4Document_BlankNameOrRoute_Throws(string documentName, string routePattern)
    {
        // Act & Assert
        Should.Throw<ArgumentException>(() => new ScalarOptions().AddLikeC4Document(documentName, routePattern: routePattern));
        Should.Throw<ArgumentNullException>(() => ScalarLikeC4AspireExtensions.AddLikeC4Document<ScalarOptions>(null!));
    }
}
