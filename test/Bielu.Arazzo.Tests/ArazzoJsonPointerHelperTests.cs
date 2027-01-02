using System.Text.Json.Nodes;
using Bielu.Arazzo.Expressions;
using Shouldly;
using Xunit;

namespace Bielu.Arazzo.Tests;

public class ArazzoJsonPointerHelperTests
{
    // The example document of RFC 6901 §5, with a nested object and array added.
    private const string Document = """
        {"foo":["bar","baz"],"":0,"a/b":1,"c%d":2,"e^f":3,"g|h":4,"i\\j":5,"k\"l":6," ":7,"m~n":8,"~1":9,
         "nested":{"items":[{"id":1},null]}}
        """;

    [Theory]
    [InlineData("/foo", """["bar","baz"]""")]
    [InlineData("/foo/0", "\"bar\"")]
    [InlineData("/", "0")]
    [InlineData("/a~1b", "1")]
    [InlineData("/c%d", "2")]
    [InlineData("/e^f", "3")]
    [InlineData("/g|h", "4")]
    [InlineData("/i\\j", "5")]
    [InlineData("/k\"l", "6")]
    [InlineData("/ ", "7")]
    [InlineData("/m~0n", "8")]
    [InlineData("/~01", "9")]
    [InlineData("/nested/items/0/id", "1")]
    public void Evaluate_PointerToAValue_ReturnsIt(string pointer, string expectedJson)
    {
        // Act
        var result = ArazzoJsonPointerHelper.Evaluate(pointer, JsonNode.Parse(Document));

        // Assert
        result!.ToJsonString().ShouldBe(JsonNode.Parse(expectedJson)!.ToJsonString());
    }

    [Theory]
    [InlineData("/missing")]
    [InlineData("/foo/2")]
    [InlineData("/foo/-")]
    [InlineData("/foo/-1")]
    [InlineData("/foo/+1")]
    [InlineData("/foo/00")]
    [InlineData("/foo/01")]
    [InlineData("/foo/99999999999")]
    [InlineData("/foo/bar")]
    [InlineData("/foo/0/bar")]
    [InlineData("/nested/items/1")]
    [InlineData("/nested/items/1/id")]
    [InlineData("foo")]
    [InlineData("/m~n")]
    public void Evaluate_PointerToNothing_ReturnsNull(string pointer)
    {
        ArazzoJsonPointerHelper.Evaluate(pointer, JsonNode.Parse(Document)).ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Evaluate_NoPointer_ReturnsTheWholeValue(string? pointer)
    {
        // Arrange
        var root = JsonNode.Parse(Document);

        // Act & Assert
        ArazzoJsonPointerHelper.Evaluate(pointer, root).ShouldBeSameAs(root);
    }

    [Theory]
    [InlineData("", new string[0])]
    [InlineData("/", new[] { "" })]
    [InlineData("/a~1b/m~0n/~01", new[] { "a/b", "m~n", "~1" })]
    public void TryParse_WellFormedPointer_ReturnsUnescapedSegments(string pointer, string[] expected)
    {
        ArazzoJsonPointerHelper.TryParse(pointer, out var segments).ShouldBeTrue();
        segments.ShouldBe(expected);
    }

    [Theory]
    [InlineData("foo")]
    [InlineData("#/foo")]
    [InlineData("/a~")]
    [InlineData("/a~2b")]
    [InlineData("/a~0~")]
    public void TryParse_MalformedPointer_ReturnsFalse(string pointer)
    {
        ArazzoJsonPointerHelper.TryParse(pointer, out var segments).ShouldBeFalse();
        segments.ShouldBeNull();
    }
}
