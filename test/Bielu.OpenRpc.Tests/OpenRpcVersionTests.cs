using Shouldly;
using Xunit;

namespace Bielu.OpenRpc.Tests;

public class OpenRpcVersionTests
{
    [Theory]
    [InlineData("1.0.0", OpenRpcVersion.V1_0)]
    [InlineData("1.1.12", OpenRpcVersion.V1_1)]
    [InlineData("1.2.6", OpenRpcVersion.V1_2)]
    [InlineData("1.3.2", OpenRpcVersion.V1_3)]
    [InlineData("1.4.1", OpenRpcVersion.V1_4)]
    [InlineData("1.4.10", OpenRpcVersion.V1_4)]
    [InlineData("1.4.2147483648", OpenRpcVersion.V1_4)]
    public void TryParse_AcceptsImplementedVersions(string text, OpenRpcVersion expected)
    {
        // Act
        var parsed = OpenRpcVersionExtensions.TryParse(text, out var version);

        // Assert
        parsed.ShouldBeTrue();
        version.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1.4")]
    [InlineData("1.4.1.0")]
    [InlineData("1.4.x")]
    [InlineData("1.5.0")]
    [InlineData("1.10.0")]
    [InlineData("2.0.0")]
    [InlineData("v1.4.0")]
    [InlineData("01.4.0")]
    [InlineData("1.04.1")]
    [InlineData("1.4.01")]
    [InlineData("1.4.-1")]
    [InlineData("1.4.+1")]
    [InlineData("1.4. 1")]
    public void TryParse_RejectsOtherStrings(string? text)
    {
        // Act
        var parsed = OpenRpcVersionExtensions.TryParse(text, out var version);

        // Assert
        parsed.ShouldBeFalse();
        version.ShouldBe(OpenRpcVersion.V1_0);
    }

    [Theory]
    [InlineData(OpenRpcVersion.V1_0, "1.0.0")]
    [InlineData(OpenRpcVersion.V1_4, "1.4.0")]
    public void ToVersionString_ReturnsMajorMinorZero(OpenRpcVersion version, string expected)
    {
        version.ToVersionString().ShouldBe(expected);
    }

    [Fact]
    public void ToVersionString_ThrowsForUndefinedValue()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => ((OpenRpcVersion)99).ToVersionString());
    }

    [Fact]
    public void Latest_IsVersion14()
    {
        OpenRpcVersionExtensions.Latest.ShouldBe(OpenRpcVersion.V1_4);
    }
}
