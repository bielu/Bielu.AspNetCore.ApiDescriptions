using Scalar.AspNetCore;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.OpenRpc.Scalar.Tests.Unit;

public class ScalarOpenRpcOptionsExtensionsTests
{
    [Fact]
    public void WithOpenRpc_InjectsPluginScript()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act
        var result = options.WithOpenRpc();

        // Assert
        result.ShouldBeSameAs(options);
        options.HeadContent.ShouldNotBeNull();
        options.HeadContent.ShouldContain("src=\"/bielu/scalar/openrpc/plugin.js\"");
        // The bundle reads its documents from Scalar's sources, so no global is written.
        options.HeadContent.ShouldNotContain(ScalarOpenRpcOptionsExtensions.GlobalVariableName);
    }

    [Fact]
    public void WithOpenRpc_CustomAssetsPath_IsUsedForTheScriptTag()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act
        options.WithOpenRpc("/custom/openrpc/");

        // Assert
        options.HeadContent.ShouldNotBeNull();
        options.HeadContent.ShouldContain("src=\"/custom/openrpc/plugin.js\"");
    }

    [Fact]
    public void WithOpenRpc_ExistingHeadContent_IsKept()
    {
        // Arrange
        var options = new ScalarOptions { HeadContent = "<meta name=\"x\" />" };

        // Act
        options.WithOpenRpc();

        // Assert
        options.HeadContent.ShouldStartWith("<meta name=\"x\" />");
        options.HeadContent.ShouldContain("src=\"/bielu/scalar/openrpc/plugin.js\"");
    }

    [Fact]
    public void WithOpenRpc_NullOptions_Throws()
    {
        // Arrange
        ScalarOptions options = null!;

        // Act / Assert
        Should.Throw<ArgumentNullException>(() => options.WithOpenRpc());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void WithOpenRpc_NullOrEmptyAssetsPath_Throws(string? assetsPath)
    {
        // Arrange
        var options = new ScalarOptions();

        // Act / Assert
        Should.Throw<ArgumentException>(() => options.WithOpenRpc(assetsPath!));
    }

    [Fact]
    public void AddOpenRpcDocument_NullOptions_Throws()
    {
        // Arrange
        ScalarOptions options = null!;

        // Act / Assert
        Should.Throw<ArgumentNullException>(() => options.AddOpenRpcDocument());
    }

    [Theory]
    [InlineData("", "/openrpc/{documentName}.json")]
    [InlineData("v1", "")]
    [InlineData(null, "/openrpc/{documentName}.json")]
    [InlineData("v1", null)]
    public void AddOpenRpcDocument_NullOrEmptyArguments_Throw(string? documentName, string? routePattern)
    {
        // Arrange
        var options = new ScalarOptions();

        // Act / Assert
        Should.Throw<ArgumentException>(() => options.AddOpenRpcDocument(documentName!, routePattern: routePattern!));
    }

    [Fact]
    public void AddOpenRpcDocument_ValidArguments_ReturnsTheSameOptions()
    {
        // Arrange
        var options = new ScalarOptions();

        // Act
        var result = options.AddOpenRpcDocument("v1", "Calculator");

        // Assert
        result.ShouldBeSameAs(options);
    }
}
