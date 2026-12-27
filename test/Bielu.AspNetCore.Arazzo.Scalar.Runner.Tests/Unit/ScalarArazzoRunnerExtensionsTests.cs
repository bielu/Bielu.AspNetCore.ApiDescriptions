using Scalar.AspNetCore;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.Arazzo.Scalar.Runner.Tests.Unit;

public class ScalarArazzoRunnerExtensionsTests
{
    [Fact]
    public void WithArazzoRunner_ExistingHeadContent_AddsTheScriptAfterIt()
    {
        // Arrange
        var options = new ScalarOptions { HeadContent = "<meta name=\"x\" />" };

        // Act
        var result = options.WithArazzoRunner();

        // Assert
        result.ShouldBeSameAs(options);
        options.HeadContent.ShouldStartWith("<meta name=\"x\" />");
        options.HeadContent.ShouldContain("src=\"/bielu/scalar/arazzo-runner/plugin.js\"");
    }

    [Fact]
    public void WithArazzoRunner_CustomAssetsPath_IsUsedForTheScriptTag()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act
        options.WithArazzoRunner("/custom/runner/");

        // Assert
        options.HeadContent.ShouldNotBeNull();
        options.HeadContent.ShouldContain("src=\"/custom/runner/plugin.js\"");
    }

    [Fact]
    public void WithArazzoRunner_NullOptions_Throws()
    {
        // Arrange
        ScalarOptions options = null!;

        // Act / Assert
        Should.Throw<ArgumentNullException>(() => options.WithArazzoRunner());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void WithArazzoRunner_NullOrEmptyAssetsPath_Throws(string? assetsPath)
    {
        // Arrange
        var options = new ScalarOptions();

        // Act / Assert
        Should.Throw<ArgumentException>(() => options.WithArazzoRunner(assetsPath!));
    }
}
