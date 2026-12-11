using Bielu.AspNetCore.AsyncApi.Helpers;
using ByteBard.AsyncAPI.Models;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Tests.Unit;

/// <summary>
/// <see cref="AttributeMetadataMapper.AddTags"/> keeps a tag's free-text name, but registers it in
/// <c>components/tags</c> under a key AsyncAPI allows.
/// </summary>
public class AttributeMetadataMapperTagTests
{
    [Fact]
    public void AddTags_NameWithCharactersNotAllowedInKeys_RegistersItUnderASanitizedKey()
    {
        // Arrange
        var document = new AsyncApiDocument { Components = new AsyncApiComponents() };
        var target = new List<AsyncApiTag>();

        // Act
        AttributeMetadataMapper.AddTags(document, target, ["quoted \"tag\""]);

        // Assert
        target.Single().Name.ShouldBe("quoted \"tag\"");
        document.Components.Tags.Keys.ShouldBe(["quotedtag"]);
        document.Components.Tags["quotedtag"].Name.ShouldBe("quoted \"tag\"");
    }

    [Fact]
    public void AddTags_TwoNamesSanitizingToTheSameKey_GivesTheSecondANumberedKey()
    {
        // Arrange
        var document = new AsyncApiDocument { Components = new AsyncApiComponents() };

        // Act
        AttributeMetadataMapper.AddTags(document, new List<AsyncApiTag>(), ["my tag", "my-tag", "my/tag", "mytag"]);

        // Assert
        document.Components.Tags.ToDictionary(pair => pair.Key, pair => pair.Value.Name).ShouldBe(
            new Dictionary<string, string>
            {
                ["mytag"] = "my tag",
                ["my-tag"] = "my-tag",
                ["mytag-2"] = "my/tag",
                ["mytag-3"] = "mytag",
            },
            ignoreOrder: true);
    }

    [Fact]
    public void AddTags_SameNameTwice_RegistersItOnce()
    {
        // Arrange
        var document = new AsyncApiDocument { Components = new AsyncApiComponents() };
        var target = new List<AsyncApiTag>();

        // Act
        AttributeMetadataMapper.AddTags(document, target, ["a b"]);
        AttributeMetadataMapper.AddTags(document, target, ["a b"]);

        // Assert
        target.Count.ShouldBe(2);
        document.Components.Tags.Keys.ShouldBe(["ab"]);
    }

    [Theory]
    [InlineData("日本 ✓")]
    [InlineData("   ")]
    public void AddTags_NameWithNothingAllowedInKeys_FallsBackToTag(string name)
    {
        // Arrange
        var document = new AsyncApiDocument { Components = new AsyncApiComponents() };

        // Act
        AttributeMetadataMapper.AddTags(document, new List<AsyncApiTag>(), [name]);

        // Assert
        document.Components.Tags.Keys.ShouldBe(["tag"]);
        document.Components.Tags["tag"].Name.ShouldBe(name);
    }
}
