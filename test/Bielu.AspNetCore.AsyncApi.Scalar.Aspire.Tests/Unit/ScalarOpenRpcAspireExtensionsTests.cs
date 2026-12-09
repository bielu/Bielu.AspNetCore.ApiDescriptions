using System.Reflection;
using System.Text.Json.Nodes;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Bielu.AspNetCore.LikeC4.Scalar.Aspire;
using Bielu.AspNetCore.OpenRpc.Scalar.Aspire;
using global::Scalar.Aspire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Scalar.Aspire.Tests.Unit;

/// <summary>
/// Unit tests for the <c>WithOpenRpc</c> and <c>AddOpenRpcDocument</c> AppHost extensions. They only shape the Aspire
/// app model, so nothing is started.
/// </summary>
public class ScalarOpenRpcAspireExtensionsTests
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

    private static string FindOpenRpcPackageJson()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "Bielu.AspNetCore.OpenRpc.Scalar", "assets", "package.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("Could not find the @bielu/scalar-openrpc package.json above the test output.");
    }

    [Fact]
    public async Task WithOpenRpc_Default_AddsThePinnedPluginUrl()
    {
        // Act
        var pluginUrls = await GetPluginUrlsAsync(scalar => scalar.WithOpenRpc());

        // Assert
        pluginUrls.ShouldHaveSingleItem().ShouldBe(ScalarOpenRpcAspireExtensions.DefaultPluginUrl);
    }

    [Fact]
    public void DefaultPluginUrl_PinsTheOpenRpcPackageVersion()
    {
        // Arrange
        var packageJson = JsonNode.Parse(File.ReadAllText(FindOpenRpcPackageJson()))!;
        var name = packageJson["name"]!.GetValue<string>();
        var version = packageJson["version"]!.GetValue<string>();

        // Act
        var url = ScalarOpenRpcAspireExtensions.DefaultPluginUrl;

        // Assert
        name.ShouldBe("@bielu/scalar-openrpc");
        url.ShouldBe($"https://cdn.jsdelivr.net/npm/{name}@{version}/dist/scalar-plugin.mjs");
    }

    [Fact]
    public async Task WithOpenRpc_CustomUrl_AddsIt()
    {
        // Act
        var pluginUrls = await GetPluginUrlsAsync(scalar => scalar.WithOpenRpc("https://cdn.example.com/openrpc.mjs"));

        // Assert
        pluginUrls.ShouldHaveSingleItem().ShouldBe("https://cdn.example.com/openrpc.mjs");
    }

    [Fact]
    public async Task WithOpenRpc_WithLikeC4_KeepsBothPlugins()
    {
        // Act
        var pluginUrls = await GetPluginUrlsAsync(scalar => scalar.WithLikeC4().WithOpenRpc());

        // Assert
        pluginUrls.ShouldBe([ScalarLikeC4AspireExtensions.DefaultPluginUrl, ScalarOpenRpcAspireExtensions.DefaultPluginUrl]);
    }

    [Fact]
    public async Task WithOpenRpc_InvalidArguments_Throw()
    {
        // Arrange
        await using var builder = DistributedApplicationTestingBuilder.Create();
        var scalar = builder.AddScalarApiReference();

        // Act & Assert
        Should.Throw<ArgumentNullException>(() => ScalarOpenRpcAspireExtensions.WithOpenRpc(null!));
        Should.Throw<ArgumentNullException>(() => scalar.WithOpenRpc(pluginUrl: null!));
        Should.Throw<ArgumentException>(() => scalar.WithOpenRpc(pluginUrl: ""));
    }

    [Fact]
    public void AddOpenRpcDocument_Defaults_AddsTheMapOpenRpcRoute()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act
        var result = options.AddOpenRpcDocument();

        // Assert
        result.ShouldBeSameAs(options);
        var document = GetDocuments(options).ShouldHaveSingleItem();
        document.Name.ShouldBe("v1");
        document.Title.ShouldBeNull();
        document.RoutePattern.ShouldBe("/openrpc/{documentName}.json");
        document.IsDefault.ShouldBeFalse();
    }

    [Fact]
    public void AddOpenRpcDocument_NextToOpenApi_AddsASecondSource()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act
        options
            .AddDocument("v1")
            .AddOpenRpcDocument("calculator", "Calculator", "/rpc/{documentName}.openrpc.json", isDefault: true);

        // Assert
        var documents = GetDocuments(options);
        documents.Count.ShouldBe(2);
        var openRpc = documents[1];
        openRpc.Name.ShouldBe("calculator");
        openRpc.Title.ShouldBe("Calculator");
        openRpc.RoutePattern.ShouldBe("/rpc/{documentName}.openrpc.json");
        openRpc.IsDefault.ShouldBeTrue();
    }

    [Theory]
    [InlineData("", "/openrpc/{documentName}.json")]
    [InlineData("v1", "")]
    public void AddOpenRpcDocument_BlankNameOrRoute_Throws(string documentName, string routePattern)
    {
        // Act & Assert
        Should.Throw<ArgumentException>(() => new ScalarOptions().AddOpenRpcDocument(documentName, routePattern: routePattern));
    }

    [Fact]
    public void AddOpenRpcDocument_NullOptions_Throws()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() => ScalarOpenRpcAspireExtensions.AddOpenRpcDocument<ScalarOptions>(null!));
    }
}
