using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Bielu.AspNetCore.Arazzo.Scalar.Aspire;
using Bielu.AspNetCore.Arazzo.Scalar.Runner.Aspire;
using global::Scalar.Aspire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Scalar.Aspire.Tests.Unit;

/// <summary>
/// Unit tests for the <c>WithArazzoRunner</c> AppHost extensions. They only shape the Aspire app model, so nothing is
/// started.
/// </summary>
public class ScalarArazzoRunnerAspireExtensionsTests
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

    [Fact]
    public async Task WithArazzoRunner_NextToWithArazzo_AddsThePinnedPluginUrl()
    {
        // Act
        var pluginUrls = await GetPluginUrlsAsync(scalar => scalar.WithArazzo().WithArazzoRunner());

        // Assert
        pluginUrls.ShouldBe([ScalarArazzoAspireExtensions.DefaultPluginUrl, ScalarArazzoRunnerAspireExtensions.DefaultPluginUrl]);
        ScalarArazzoRunnerAspireExtensions.DefaultPluginUrl.ShouldStartWith("https://cdn.jsdelivr.net/npm/@bielu/scalar-arazzo-runner@");
        ScalarArazzoRunnerAspireExtensions.DefaultPluginUrl.ShouldEndWith("/dist/scalar-plugin.mjs");
    }

    [Fact]
    public async Task WithArazzoRunner_CustomUrl_AddsIt()
    {
        // Act
        var pluginUrls = await GetPluginUrlsAsync(scalar => scalar.WithArazzoRunner("https://cdn.example.com/runner.mjs"));

        // Assert
        pluginUrls.ShouldHaveSingleItem().ShouldBe("https://cdn.example.com/runner.mjs");
    }

    [Fact]
    public async Task WithArazzoRunner_InvalidArguments_Throw()
    {
        // Arrange
        await using var builder = DistributedApplicationTestingBuilder.Create();
        var scalar = builder.AddScalarApiReference();

        // Act & Assert
        Should.Throw<ArgumentNullException>(() => ScalarArazzoRunnerAspireExtensions.WithArazzoRunner(null!));
        Should.Throw<ArgumentException>(() => scalar.WithArazzoRunner(pluginUrl: ""));
    }

    [Fact]
    public async Task WithArazzoRunnerOptions_NoOptions_AddsThePinnedPluginUrlUnchanged()
    {
        // Act
        var pluginUrls = await GetPluginUrlsAsync(scalar => scalar.WithArazzoRunnerOptions(_ => { }));

        // Assert
        pluginUrls.ShouldHaveSingleItem().ShouldBe(ScalarArazzoRunnerAspireExtensions.DefaultPluginUrl);
    }

    [Fact]
    public async Task WithArazzoRunnerOptions_AllOptions_EncodesThemAndKeepsTheUrlsOwnQueryAndFragment()
    {
        // Act
        var pluginUrls = await GetPluginUrlsAsync(scalar => scalar.WithArazzoRunnerOptions(runner =>
        {
            runner.PluginUrl = "https://cdn.example.com/runner.mjs?v=2#top";
            runner.BrokerPath = "http://localhost:5000/a&b=c/broker";
            runner.AskExtension = "x-question";
            runner.IgnoreProxy = true;
        }));

        // Assert
        var url = new Uri(pluginUrls.ShouldHaveSingleItem());
        var query = System.Web.HttpUtility.ParseQueryString(url.Query);
        query["v"].ShouldBe("2");
        query["brokerPath"].ShouldBe("http://localhost:5000/a&b=c/broker");
        query["askExtension"].ShouldBe("x-question");
        query["ignoreProxy"].ShouldBe("true");
        url.Fragment.ShouldBe("#top");
    }

    [Theory]
    [InlineData("/bielu/scalar/broker")]
    [InlineData("localhost:5000/broker")]
    [InlineData("")]
    public async Task WithArazzoRunnerOptions_BrokerPathNotAnAbsoluteHttpUrl_Throws(string brokerPath)
    {
        // Arrange
        await using var builder = DistributedApplicationTestingBuilder.Create();
        var scalar = builder.AddScalarApiReference();

        // Act & Assert
        Should.Throw<ArgumentException>(() => scalar.WithArazzoRunnerOptions(runner => runner.BrokerPath = brokerPath))
            .Message.ShouldContain("is not an absolute HTTP URL");
    }

    [Theory]
    [InlineData("http://localhost:5000/broker?a=1")]
    [InlineData("http://localhost:5000/broker?")]
    [InlineData("https://localhost:5000/broker#top")]
    public async Task WithArazzoRunnerOptions_BrokerPathWithQueryOrFragment_Throws(string brokerPath)
    {
        // Arrange
        await using var builder = DistributedApplicationTestingBuilder.Create();
        var scalar = builder.AddScalarApiReference();

        // Act & Assert
        Should.Throw<ArgumentException>(() => scalar.WithArazzoRunnerOptions(runner => runner.BrokerPath = brokerPath))
            .Message.ShouldContain("has a query or fragment");
    }

    [Fact]
    public async Task WithArazzoRunnerOptions_InvalidArguments_Throw()
    {
        // Arrange
        await using var builder = DistributedApplicationTestingBuilder.Create();
        var scalar = builder.AddScalarApiReference();

        // Act & Assert
        Should.Throw<ArgumentNullException>(() => ScalarArazzoRunnerAspireExtensions.WithArazzoRunnerOptions(null!, _ => { }));
        Should.Throw<ArgumentNullException>(() => scalar.WithArazzoRunnerOptions(null!));
        Should.Throw<ArgumentException>(() => scalar.WithArazzoRunnerOptions(runner => runner.PluginUrl = ""));
        Should.Throw<ArgumentException>(() => scalar.WithArazzoRunnerOptions(runner => runner.AskExtension = "ask"))
            .Message.ShouldContain("'x-' followed by a name");
    }
}
