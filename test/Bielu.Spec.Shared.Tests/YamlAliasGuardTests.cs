using Bielu.Spec.Shared;
using Shouldly;
using Xunit;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Bielu.Spec.Shared.Tests;

public class YamlAliasGuardTests
{
    /// <summary>Every level holds ten aliases to the one before, so each makes the document ten times larger.</summary>
    private static string Nested(int levels)
    {
        var yaml = "a0: &a0 [x, x, x, x, x, x, x, x, x, x]\n";
        for (var level = 1; level <= levels; level++)
        {
            yaml += $"a{level}: &a{level} [{string.Join(", ", Enumerable.Repeat($"*a{level - 1}", 10))}]\n";
        }

        return yaml;
    }

    [Fact]
    public void ThrowIfUnsafe_ThrowsForNull()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() => YamlAliasGuard.ThrowIfUnsafe(null!));
    }

    [Theory]
    [InlineData("a: &x [*x]")]
    [InlineData("a: &x {b: *x}")]
    [InlineData("? &a [*a]\n: x\n")]
    [InlineData("a: &x [*y]\nb: &y [*x]\n")]
    [InlineData("a: *x\nb: &x 1\n")]
    [InlineData("a: &x 1\n---\nb: *x\n")]
    public void ThrowIfUnsafe_ThrowsForCyclicOrUndefinedAlias(string yaml)
    {
        // Act & Assert
        Should.Throw<YamlException>(() => YamlAliasGuard.ThrowIfUnsafe(yaml));
    }

    [Fact]
    public void ThrowIfUnsafe_ThrowsForNestedAliases()
    {
        // Act & Assert
        Should.Throw<YamlException>(() => YamlAliasGuard.ThrowIfUnsafe(Nested(30)));
    }

    [Fact]
    public void ThrowIfUnsafe_ThrowsForLongScalarRepeated()
    {
        // Arrange
        var yaml = $"a: &a {new string('x', 1_000_000)}\nb: [{string.Join(", ", Enumerable.Repeat("*a", 100))}]\n";

        // Act & Assert
        Should.Throw<YamlException>(() => YamlAliasGuard.ThrowIfUnsafe(yaml));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"a\": \"*x\", \"b\": [1, null]}")]
    [InlineData("a: &x [1]\nb: *x\nc: [*x, *x]\n")]
    [InlineData("a: &x [&x 1, *x]\n")]
    [InlineData("a: [1, 2\nb: }")]
    public void ThrowIfUnsafe_AcceptsOtherContent(string content)
    {
        // Act & Assert
        Should.NotThrow(() => YamlAliasGuard.ThrowIfUnsafe(content));
    }

    [Fact]
    public void ThrowIfUnsafe_DoesNotLimitContentWithoutAliases()
    {
        // Arrange
        var yaml = string.Concat(Enumerable.Repeat("- x\n", 200_000));

        // Act & Assert
        Should.NotThrow(() => YamlAliasGuard.ThrowIfUnsafe(yaml));
    }

    [Fact]
    public void ThrowIfUnsafe_ThrowsForNestingBuiltFromAliases()
    {
        // Arrange: no node is deeper than 51 levels as written, but each wraps the one before it.
        var (start, end) = (new string('[', 50), new string(']', 50));
        var yaml = $"a: &a {start}x{end}\nb: &b {start}*a{end}\nc: {start}*b{end}\n";

        // Act & Assert
        Should.Throw<YamlException>(() => YamlAliasGuard.ThrowIfUnsafe(yaml));
        Should.Throw<YamlException>(() => YamlToJsonNodeConverter.Convert(new StringReader(yaml)));
    }

    [Theory]
    [InlineData(99, true)]
    [InlineData(100, false)]
    public void ThrowIfUnsafe_AllowsTheNestingYamlDotNetReads(int levels, bool allowed)
    {
        // Arrange: the mapping is one level more.
        var yaml = $"a: {new string('[', levels)}{new string(']', levels)}\n";

        // Act
        var refused = Record.Exception(() => YamlAliasGuard.ThrowIfUnsafe(yaml));
        var unreadable = Record.Exception(() => new YamlStream().Load(new StringReader(yaml)));

        // Assert
        (refused is null).ShouldBe(allowed);
        (unreadable is null).ShouldBe(allowed);
    }

    [Fact]
    public void Convert_ThrowsForNestedAliases()
    {
        // Act & Assert
        Should.Throw<YamlException>(() => YamlToJsonNodeConverter.Convert(new StringReader(Nested(30))));
    }
}
