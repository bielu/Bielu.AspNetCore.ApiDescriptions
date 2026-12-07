using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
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
    [InlineData(typeof(Outer<string>.Payload), "PayloadOfString")]
    public void FriendlyName_DescribesType(Type type, string expected)
    {
        OpenRpcSchemaRegistry.FriendlyName(type).ShouldBe(expected);
    }

    [Fact]
    public void GetSchema_TypeNestedInGenericType_IsDescribed()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        var schema = registry.GetSchema(typeof(Outer<string>.Payload));

        // Assert
        schema["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/PayloadOfString");
    }

    [Fact]
    public void GetSchema_NullablePropertyOfTypeSeenTwice_StaysNullable()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        registry.GetSchema(typeof(Root));

        // Assert
        foreach (var name in new[] { "first", "second" })
        {
            var favorite = registry.Components["Owner"]!["properties"]![name]!["anyOf"]!.AsArray();
            favorite[0]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Toy");
            favorite[1]!["type"]!.GetValue<string>().ShouldBe("null");
        }

        registry.Components["Root"]!["properties"]!["second"]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Owner");
        ShouldOnlyReferenceComponents(registry);
    }

    [Fact]
    public void GetSchema_NullableCollectionOfTypeSeenTwice_StaysNullable()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        registry.GetSchema(typeof(Bags));

        // Assert
        var toys = registry.Components["Bag"]!["properties"]!["toys"]!["anyOf"]!.AsArray();
        toys[0]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/ListOfToy");
        toys[1]!["type"]!.GetValue<string>().ShouldBe("null");
        registry.Components["ListOfToy"]!["type"]!.GetValue<string>().ShouldBe("array");
        ShouldOnlyReferenceComponents(registry);
    }

    [Theory]
    [InlineData(typeof(Shape))]
    [InlineData(typeof(CircleAndShape))]
    [InlineData(typeof(TwoShapes))]
    public void GetSchema_PolymorphicLayouts_OnlyReferenceComponents(Type type)
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        registry.GetSchema(type);

        // Assert
        ShouldOnlyReferenceComponents(registry);
    }

    [Fact]
    public void GetSchema_PolymorphicBaseType_KeepsEveryBranch()
    {
        // Arrange
        var registry = CreateRegistry();

        // Act
        var schema = registry.GetSchema(typeof(Shape));

        // Assert
        schema["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Shape");
        var branches = registry.Components["Shape"]!["anyOf"]!.AsArray();
        branches.Select(b => b!["properties"]!["$type"]!["const"]!.GetValue<string>()).ShouldBe(["circle", "shape"]);
        branches[0]!["properties"]!["radius"].ShouldNotBeNull();
        branches[1]!["properties"]!["sides"].ShouldNotBeNull();
        registry.Components.Keys.ShouldNotContain("Circle");
        ShouldOnlyReferenceComponents(registry);
    }

    /// <summary>Every <c>$ref</c> left in the components points at a component, not at a path that hoisting moved.</summary>
    private static void ShouldOnlyReferenceComponents(OpenRpcSchemaRegistry registry)
    {
        foreach (var component in registry.Components.Values)
        {
            foreach (var reference in References(component))
            {
                reference.ShouldStartWith("#/components/schemas/");
            }
        }
    }

    private static IEnumerable<string> References(JsonNode? node) => node switch
    {
        JsonObject obj => obj.SelectMany(property => property.Key == "$ref" && property.Value is JsonValue value
            ? [value.GetValue<string>()]
            : References(property.Value)),
        JsonArray array => array.SelectMany(References),
        _ => [],
    };

    [Fact]
    public void AllowNull_AddsNullOnlyWhenMissing()
    {
        // Act & Assert
        OpenRpcSchemaRegistry.AllowNull(new JsonObject { ["type"] = "string" })["type"]!.AsArray().Select(t => t!.GetValue<string>()).ShouldBe(["string", "null"]);
        OpenRpcSchemaRegistry.AllowNull(new JsonObject { ["$ref"] = "#/components/schemas/Pet" })["anyOf"]!.AsArray().Count.ShouldBe(2);
        var alreadyNullable = new JsonObject { ["type"] = new JsonArray("string", "null") };
        OpenRpcSchemaRegistry.AllowNull(alreadyNullable).ShouldBeSameAs(alreadyNullable);
        var anything = new JsonObject();
        OpenRpcSchemaRegistry.AllowNull(anything).ShouldBeSameAs(anything);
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

public sealed class Outer<T>
{
    public sealed class Payload
    {
        public int Size { get; set; }
    }
}

public sealed record Toy(int Id);

public sealed record Owner(Toy? First, Toy? Second);

public sealed record Root(Owner First, Owner Second);

public sealed record Bag(List<Toy>? Toys);

public sealed record Bags(Bag First, Bag Second);

public sealed record CircleAndShape(Circle Circle, Shape Shape);

public sealed record TwoShapes(Shape First, Shape Second);

[JsonDerivedType(typeof(Circle), "circle")]
[JsonDerivedType(typeof(Shape), "shape")]
public class Shape
{
    public int Sides { get; set; }
}

public sealed class Circle : Shape
{
    public double Radius { get; set; }
}
