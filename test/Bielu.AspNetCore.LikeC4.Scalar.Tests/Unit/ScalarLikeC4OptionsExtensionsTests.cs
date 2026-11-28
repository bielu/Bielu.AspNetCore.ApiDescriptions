using Scalar.AspNetCore;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.LikeC4.Scalar.Tests.Unit;

public class ScalarLikeC4OptionsExtensionsTests
{
    [Fact]
    public void WithLikeC4_InjectsPluginScript()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act
        var result = options.WithLikeC4();

        // Assert
        result.ShouldBeSameAs(options);
        options.HeadContent.ShouldNotBeNull();
        options.HeadContent.ShouldContain("src=\"/bielu/scalar/likec4/plugin.js\"");
        // The bundle reads its models from Scalar's sources, so no global is written.
        options.HeadContent.ShouldNotContain(ScalarLikeC4OptionsExtensions.GlobalVariableName);
    }

    [Fact]
    public void WithLikeC4_CustomAssetsPath_IsUsedForTheScriptTag()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act
        options.WithLikeC4("/custom/likec4/");

        // Assert
        options.HeadContent.ShouldNotBeNull();
        options.HeadContent.ShouldContain("src=\"/custom/likec4/plugin.js\"");
    }

    [Fact]
    public void WithLikeC4_KeepsExistingHeadContent()
    {
        // Arrange
        var options = new ScalarOptions { HeadContent = "<meta name=\"x\" />" };

        // Act
        options.WithLikeC4();

        // Assert
        options.HeadContent.ShouldStartWith("<meta name=\"x\" />");
        options.HeadContent.ShouldContain("src=\"/bielu/scalar/likec4/plugin.js\"");
    }

    [Fact]
    public void WithLikeC4_ThrowsForNullOptions()
    {
        // Arrange
        ScalarOptions options = null!;

        // Act / Assert
        Should.Throw<ArgumentNullException>(() => options.WithLikeC4());
    }

    [Fact]
    public void WithLikeC4_ThrowsForEmptyAssetsPath()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act / Assert
        Should.Throw<ArgumentException>(() => options.WithLikeC4(string.Empty));
    }

    [Fact]
    public void AddLikeC4Document_ThrowsForNullOptions()
    {
        // Arrange
        ScalarOptions options = null!;

        // Act / Assert
        Should.Throw<ArgumentNullException>(() => options.AddLikeC4Document());
    }

    [Theory]
    [InlineData("", "/{documentName}.likec4.json")]
    [InlineData("architecture", "")]
    public void AddLikeC4Document_ThrowsForEmptyArguments(string documentName, string routePattern)
    {
        // Arrange
        var options = new ScalarOptions();

        // Act / Assert
        Should.Throw<ArgumentException>(() => options.AddLikeC4Document(documentName, routePattern: routePattern));
    }

    [Fact]
    public void AddLikeC4Document_ReturnsTheSameOptions()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act
        var result = options.AddLikeC4Document("architecture", "Architecture");

        // Assert
        result.ShouldBeSameAs(options);
    }
}
