using System.Reflection;
using Bielu.AspNetCore.AsyncApi.Overlay;
using Bielu.AspNetCore.Overlay;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Overlay.Tests;

/// <summary>
/// The spec-neutral overlay types moved to Bielu.AspNetCore.Overlay. Code compiled against
/// Bielu.AspNetCore.AsyncApi.Overlay looks them up there, so that assembly must forward each one.
/// </summary>
public class OverlayTypeForwardingTests
{
    private static readonly Type[] MovedTypes =
    [
        typeof(OverlayApplicationException),
        typeof(OverlayDocumentFormat),
        typeof(OverlayPipeline),
        typeof(OverlaySource),
    ];

    [Fact]
    public void MovedTypes_LiveInTheSharedPackage()
    {
        MovedTypes.ShouldAllBe(type => type.Assembly.GetName().Name == "Bielu.AspNetCore.Overlay");
    }

    [Fact]
    public void AsyncApiOverlayAssembly_ForwardsEveryMovedType()
    {
        // Arrange
        var assembly = typeof(AsyncApiOverlayOptionsExtensions).Assembly;

        // Act
        var forwarded = assembly.GetForwardedTypes();

        // Assert
        forwarded.ShouldBe(MovedTypes, ignoreOrder: true);
    }

    [Theory]
    [InlineData("Bielu.AspNetCore.Overlay.OverlayPipeline")]
    [InlineData("Bielu.AspNetCore.Overlay.OverlaySource")]
    public void TypeLookup_ThroughTheOldAssembly_FindsTheMovedType(string typeName)
    {
        // Act
        var type = Type.GetType($"{typeName}, {typeof(AsyncApiOverlayOptionsExtensions).Assembly.GetName().Name}");

        // Assert
        type.ShouldNotBeNull();
        type.Assembly.GetName().Name.ShouldBe("Bielu.AspNetCore.Overlay");
    }
}
