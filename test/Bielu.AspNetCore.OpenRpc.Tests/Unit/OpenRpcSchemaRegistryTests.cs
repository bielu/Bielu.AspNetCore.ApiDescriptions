using System.Text.Json;
using System.Text.Json.Nodes;
using Bielu.AspNetCore.OpenRpc.Schemas;
using Bielu.AspNetCore.OpenRpc.Tests.Fixtures;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.OpenRpc.Tests.Unit;

public class OpenRpcSchemaRegistryTests
{
    private static OpenRpcSchemaRegistry CreateRegistry() => new(TestSerializerOptions.Strict);

    [Fact]
    public void GetSchema_Primitive_IsInlined()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        var schema = registry.GetSchema(typeof(int));

        // Assert
        schema["type"]!.GetValue<string>().ShouldBe("integer");
        registry.Components.ShouldBeEmpty();
    }

    [Fact]
    public void GetSchema_ObjectType_IsReferencedFromComponents()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        var schema = registry.GetSchema(typeof(Pet));

        // Assert
        schema["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Pet");
        var pet = registry.Components["Pet"]!;
        pet["properties"]!["id"]!["type"]!.GetValue<string>().ShouldBe("integer");
        pet["properties"]!["name"]!["type"]!.GetValue<string>().ShouldBe("string");
    }

    [Fact]
    public void GetSchema_RecursiveType_ReferencesItsOwnComponent()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        registry.GetSchema(typeof(Pet));

        // Assert
        var properties = registry.Components["Pet"]!["properties"]!;
        properties["children"]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/ListOfPet");
        registry.Components["ListOfPet"]!["items"]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Pet");
        var parent = properties["parent"]!["anyOf"]!.AsArray();
        parent[0]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Pet");
        parent[1]!["type"]!.GetValue<string>().ShouldBe("null");
        registry.Components["Pet"]!["type"]!.GetValue<string>().ShouldBe("object");
    }

    [Fact]
    public void GetSchema_GenericType_GetsReadableName()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        var schema = registry.GetSchema(typeof(Page<Pet>));

        // Assert
        schema["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/PageOfPet");
        registry.Components.Keys.ShouldBe(["Pet", "ListOfPet", "PageOfPet"], ignoreOrder: true);
    }

    [Fact]
    public void GetSchema_SameTypeTwice_IsStoredOnce()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        registry.GetSchema(typeof(Pet));
        registry.GetSchema(typeof(List<Pet>));

        // Assert
        registry.Components.Keys.ShouldBe(["Pet", "ListOfPet"], ignoreOrder: true);
    }

    [Fact]
    public void GetSchema_DifferentTypesWithSameName_GetDistinctNames()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        var first = registry.GetSchema(typeof(Pet));
        var second = registry.GetSchema(typeof(Fixtures.Other.Pet));

        // Assert
        first["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Pet");
        second["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Pet2");
    }

    [Fact]
    public void GetSchema_CollectionThatDoesNotRecur_IsInlined()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        var numbers = registry.GetSchema(typeof(List<int>));
        var tags = registry.GetSchema(typeof(List<Fixtures.Other.Pet>));

        // Assert
        numbers["items"]!["type"]!.GetValue<string>().ShouldBe("integer");
        tags["items"]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Pet");
        registry.Components.Keys.ShouldBe(["Pet"]);
    }

    [Theory]
    [InlineData(typeof(Pet), "Pet")]
    [InlineData(typeof(Pet[]), "PetArray")]
    [InlineData(typeof(Page<Pet>), "PageOfPet")]
    [InlineData(typeof(Dictionary<string, Pet>), "DictionaryOfStringAndPet")]
    public void FriendlyName_DescribesType(Type type, string expected)
    {
        OpenRpcSchemaRegistry.FriendlyName(type).ShouldBe(expected);
    }

    [Fact]
    public void GetSchema_ThrowsForNullType()
    {
        Should.Throw<ArgumentNullException>(() => CreateRegistry().GetSchema(null!));
    }

    [Fact]
    public void GetSchema_ReturnsNodeTheCallerOwns()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        var schema = registry.GetSchema(typeof(Pet));

        // Assert
        schema.Parent.ShouldBeNull();
        Should.NotThrow(() => new JsonObject { ["schema"] = schema });
    }
}
