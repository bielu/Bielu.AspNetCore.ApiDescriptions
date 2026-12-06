using Bielu.OpenRpc.Models;
using Shouldly;
using Xunit;

namespace Bielu.OpenRpc.Tests;

public class OpenRpcModelTests
{
    [Theory]
    [InlineData("contentDescriptors", "limit", "#/components/contentDescriptors/limit")]
    [InlineData("schemas", "a/b~c", "#/components/schemas/a~1b~0c")]
    [InlineData("schemas", "a b", "#/components/schemas/a%20b")]
    [InlineData("schemas", "a%20b", "#/components/schemas/a%2520b")]
    public void ToComponent_EscapesNameAsJsonPointerToken(string section, string name, string expected)
    {
        // Act
        var reference = OpenRpcReference.ToComponent(section, name);

        // Assert
        reference.Ref.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null, "name")]
    [InlineData(" ", "name")]
    [InlineData("schemas", null)]
    [InlineData("schemas", "")]
    public void ToComponent_ThrowsForMissingSectionOrName(string? section, string? name)
    {
        Should.Throw<ArgumentException>(() => OpenRpcReference.ToComponent(section!, name!));
    }

    [Fact]
    public void Referenceable_ImplicitFromValue_IsInline()
    {
        // Act
        OpenRpcReferenceable<OpenRpcTag> tag = new OpenRpcTag { Name = "pets" };

        // Assert
        tag.IsReference.ShouldBeFalse();
        tag.Value!.Name.ShouldBe("pets");
    }

    [Fact]
    public void Referenceable_ImplicitFromReference_IsReference()
    {
        // Act
        OpenRpcReferenceable<OpenRpcTag> tag = OpenRpcReference.ToComponent("tags", "pets");

        // Assert
        tag.IsReference.ShouldBeTrue();
        tag.ToJsonNode()["$ref"]!.GetValue<string>().ShouldBe("#/components/tags/pets");
    }

    [Fact]
    public void Referenceable_Of_ThrowsForNullValue()
    {
        Should.Throw<ArgumentNullException>(() => OpenRpcReferenceable<OpenRpcTag>.Of((OpenRpcTag)null!));
    }

    [Fact]
    public void Referenceable_Of_ThrowsForNullReference()
    {
        Should.Throw<ArgumentNullException>(() => OpenRpcReferenceable<OpenRpcTag>.Of((OpenRpcReference)null!));
    }

    [Fact]
    public void Referenceable_ToJsonNode_ThrowsWhenEmpty()
    {
        // Arrange
        var empty = new OpenRpcReferenceable<OpenRpcTag>();

        // Act & Assert
        Should.Throw<InvalidOperationException>(() => empty.ToJsonNode());
    }

    [Theory]
    [InlineData(OpenRpcParamStructure.Either, "either")]
    [InlineData(OpenRpcParamStructure.ByName, "by-name")]
    [InlineData(OpenRpcParamStructure.ByPosition, "by-position")]
    public void ParamStructure_RoundTripsThroughSpecString(OpenRpcParamStructure value, string text)
    {
        // Act
        var written = value.ToSpecString();
        var parsed = OpenRpcParamStructureExtensions.TryParse(text, out var read);

        // Assert
        written.ShouldBe(text);
        parsed.ShouldBeTrue();
        read.ShouldBe(value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("By-Name")]
    [InlineData("named")]
    public void ParamStructure_TryParse_RejectsUnknownValues(string? text)
    {
        // Act
        var parsed = OpenRpcParamStructureExtensions.TryParse(text, out var read);

        // Assert
        parsed.ShouldBeFalse();
        read.ShouldBe(OpenRpcParamStructure.Either);
    }

    [Fact]
    public void ParamStructure_ToSpecString_ThrowsForUndefinedValue()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => ((OpenRpcParamStructure)42).ToSpecString());
    }
}
