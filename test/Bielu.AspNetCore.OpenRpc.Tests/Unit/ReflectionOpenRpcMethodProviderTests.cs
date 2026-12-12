using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Bielu.AspNetCore.OpenRpc.Methods;
using Bielu.AspNetCore.OpenRpc.Schemas;
using Bielu.AspNetCore.OpenRpc.Tests.Fixtures;
using Bielu.OpenRpc.Models;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.OpenRpc.Tests.Unit;

public class ReflectionOpenRpcMethodProviderTests
{
    private static async Task<Dictionary<string, OpenRpcMethod>> DescribeAsync(Func<string, string>? nameTransform = null)
    {
        var provider = new ReflectionOpenRpcMethodProvider(typeof(Calculator), nameTransform);
        var context = new OpenRpcMethodProviderContext
        {
            DocumentName = "v1",
            ApplicationServices = new ServiceCollection().BuildServiceProvider(),
            Schemas = new OpenRpcSchemaRegistry(TestSerializerOptions.Strict),
        };
        var methods = await provider.GetMethodsAsync(context, CancellationToken.None);
        return methods.ToDictionary(m => m.Name);
    }

    [Fact]
    public async Task GetMethodsAsync_DescribesPublicInstanceMethodsOnly()
    {
        // Act
        var methods = await DescribeAsync();

        // Assert
        methods.Keys.ShouldBe(["Add", "calc.divide", "GetPetAsync", "ListPets", "Reset", "ResetAsync", "Log", "Plus"]);
    }

    [Fact]
    public async Task GetMethodsAsync_NameTransform_AppliesExceptToAttributeNames()
    {
        // Act
        var methods = await DescribeAsync(name => name.ToLowerInvariant());

        // Assert
        methods.Keys.ShouldContain("add");
        methods.Keys.ShouldContain("calc.divide");
    }

    [Fact]
    public async Task GetMethodsAsync_ReadsEndpointAttributes()
    {
        // Act
        var add = (await DescribeAsync())["Add"];

        // Assert
        add.Summary.ShouldBe("Adds two numbers.");
        add.Description.ShouldBe("Returns a + b.");
        add.Tags!.Select(t => t.Value!.Name).ShouldBe(["math", "arithmetic"]);
        add.Deprecated.ShouldBeNull();
    }

    [Fact]
    public async Task GetMethodsAsync_ParamsSkipCancellationTokenAndReadDescriptions()
    {
        // Act
        var divide = (await DescribeAsync())["calc.divide"];

        // Assert
        divide.Description.ShouldBe("Divides a by b.");
        divide.Params.Select(p => p.Value!.Name).ShouldBe(["a", "b"]);
        divide.Params[0].Value!.Description.ShouldBe("The dividend.");
        divide.Params.ShouldAllBe(p => p.Value!.Required == true);
        divide.Result!.Value!.Schema["type"]!.GetValue<string>().ShouldBe("number");
    }

    [Fact]
    public async Task GetMethodsAsync_OnlyParamsWithDefaults_AreOptional()
    {
        // Act
        var list = (await DescribeAsync())["ListPets"];

        // Assert
        // 'filter' may be null, but JSON-RPC servers still fail a call that leaves it out, as it has no default.
        list.Params.Select(p => p.Value!.Required).ShouldBe([true, true, null, null]);
    }

    [Fact]
    public async Task GetMethodsAsync_NullableParamWithoutDefault_IsRequired()
    {
        // Arrange
        var provider = new ReflectionOpenRpcMethodProvider(typeof(Nullables), (Func<string, string>?)null);
        var context = new OpenRpcMethodProviderContext
        {
            DocumentName = "v1",
            ApplicationServices = new ServiceCollection().BuildServiceProvider(),
            Schemas = new OpenRpcSchemaRegistry(TestSerializerOptions.Strict),
        };

        // Act
        var method = (await provider.GetMethodsAsync(context, CancellationToken.None)).Single();

        // Assert
        method.Params.Select(p => p.Value!.Required).ShouldBe([true, true, null]);
    }

    [Fact]
    public async Task GetMethodsAsync_OptionalAttributeWithoutDefault_IsRequired()
    {
        // Act
        var method = await DescribeSingleAsync(typeof(OptionalWithoutDefault));

        // Assert
        method.Params.Single().Value!.Required.ShouldBe(true);
    }

    [Fact]
    public async Task GetMethodsAsync_NullableReferenceTypes_AllowNull()
    {
        // Act
        var methods = (await DescribeAllAsync(typeof(NullableReferences))).ToDictionary(m => m.Name);

        // Assert
        var find = methods["FindAsync"];
        Types(find.Params[0].Value!.Schema).ShouldBe(["string", "null"]);
        find.Params[1].Value!.Schema["type"]!.GetValue<string>().ShouldBe("string");
        Types(find.Result!.Value!.Schema).ShouldBe(["string", "null"]);
        var pet = methods["GetPet"].Result!.Value!.Schema["anyOf"]!.AsArray();
        pet[0]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Pet");
        pet[1]!["type"]!.GetValue<string>().ShouldBe("null");
        methods["Name"].Result!.Value!.Schema["type"]!.GetValue<string>().ShouldBe("string");
        Types(methods["Count"].Result!.Value!.Schema).ShouldBe(["integer", "null"]);
    }

    [Fact]
    public async Task GetMethodsAsync_AnnotatedCollections_PreserveNullabilityAtEachUse()
    {
        // Arrange & Act
        var methods = (await DescribeAllAsync(typeof(NullableCollections))).ToDictionary(method => method.Name);

        // Assert
        var echo = methods["Echo"];
        Types(echo.Params[0].Value!.Schema["items"]!).ShouldBe(["string", "null"]);
        echo.Params[1].Value!.Schema["items"]!["type"]!.GetValue<string>().ShouldBe("string");
        Types(echo.Result!.Value!.Schema["items"]!).ShouldBe(["string", "null"]);

        var lookup = methods["Lookup"].Result!.Value!.Schema;
        var items = lookup["additionalProperties"]!["items"]!["anyOf"]!.AsArray();
        items[0]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Pet");
        items[1]!["type"]!.GetValue<string>().ShouldBe("null");
    }

    [Fact]
    public async Task GetMethodsAsync_RecursiveCollectionWithNullableItems_KeepsTheSharedComponentStrict()
    {
        // Arrange
        var conventions = ReflectionMethodConventions.Default(null);

        // Act
        var (methods, registry) = await DescribeWithAsync(typeof(NullableCollections), conventions);

        // Assert
        var result = methods.Single(method => method.Name == "Recursive").Result!.Value!.Schema;
        result["items"]!["anyOf"]!.AsArray()[1]!["type"]!.GetValue<string>().ShouldBe("null");
        registry.Components["ListOfPet"]!["items"]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Pet");
    }

    [Fact]
    public async Task GetMethodsAsync_Results_UnwrapTasks()
    {
        // Act
        var methods = await DescribeAsync();

        // Assert
        methods["GetPetAsync"].Result!.Value!.Schema["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Pet");
        methods["ListPets"].Result!.Value!.Schema["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/PageOfPet");
        methods["Reset"].Result!.Value!.Schema["type"]!.GetValue<string>().ShouldBe("null");
        methods["ResetAsync"].Result!.Value!.Schema["type"]!.GetValue<string>().ShouldBe("null");
        methods["Log"].Result.ShouldBeNull();
    }

    [Fact]
    public async Task GetMethodsAsync_Errors_MethodOverridesClass()
    {
        // Act
        var methods = await DescribeAsync();

        // Assert
        methods["Add"].Errors!.Select(e => (e.Value!.Code, e.Value.Message)).ShouldBe([(1, "Class-level failure."), (2, "Overridden by a method.")]);
        methods["calc.divide"].Errors!.Select(e => (e.Value!.Code, e.Value.Message)).ShouldBe([(1, "Class-level failure."), (2, "Division by zero.")]);
    }

    [Fact]
    public async Task GetMethodsAsync_Obsolete_IsDeprecated()
    {
        (await DescribeAsync())["Plus"].Deprecated.ShouldBe(true);
    }

    [Fact]
    public async Task GetMethodsAsync_ThrowsForNullContext()
    {
        var provider = new ReflectionOpenRpcMethodProvider(typeof(Calculator), (Func<string, string>?)null);
        await Should.ThrowAsync<ArgumentNullException>(() => provider.GetMethodsAsync(null!, CancellationToken.None));
    }

    [Fact]
    public async Task GetMethodsAsync_ClassWithoutTagsOrErrors_LeavesThemOut()
    {
        // Arrange
        var provider = new ReflectionOpenRpcMethodProvider(typeof(Plain), (Func<string, string>?)null);
        var context = new OpenRpcMethodProviderContext
        {
            DocumentName = "v1",
            ApplicationServices = new ServiceCollection().BuildServiceProvider(),
            Schemas = new OpenRpcSchemaRegistry(TestSerializerOptions.Strict),
        };

        // Act
        var method = (await provider.GetMethodsAsync(context, CancellationToken.None)).Single();

        // Assert
        method.Tags.ShouldBeNull();
        method.Errors.ShouldBeNull();
        method.Params.Single().Value!.Name.ShouldBe("value");
    }

    [Fact]
    public async Task GetMethodsAsync_SingleObjectParameter_DescribesThePropertiesDeserializationFills()
    {
        // Arrange
        var conventions = new ReflectionMethodConventions { UsesSingleObjectParameter = _ => true };

        // Act
        var (methods, _) = await DescribeWithAsync(typeof(SingleObjectTarget<FillsRequest>), conventions);
        var (bound, _) = await DescribeWithAsync(typeof(SingleObjectTarget<FillsBound>), conventions);

        // Assert
        methods.Single().Params.Select(p => p.Value!.Name).ShouldBe(["required", "setOnly", "settable", "populated"]);
        bound.Single().Params.Select(p => p.Value!.Name).ShouldBe(["name"]);
    }

    [Fact]
    public async Task GetMethodsAsync_SingleObjectPropertyWithItsOwnConverter_KeepsItInItsSchema()
    {
        // Arrange
        var conventions = new ReflectionMethodConventions { UsesSingleObjectParameter = _ => true };

        // Act
        var (methods, schemas) = await DescribeWithAsync(typeof(SingleObjectTarget<ConvertedRequest>), conventions);

        // Assert
        var parameters = methods.Single().Params.ToDictionary(p => p.Value!.Name, p => p.Value!.Schema);
        parameters["color"]["enum"]!.AsArray().Select(v => v!.GetValue<string>()).ShouldBe(["Red", "Blue"]);
        parameters["shade"]["enum"]!.AsArray().Select(v => v?.GetValue<string>()).ShouldBe(["Red", "Blue", null]);
        Types(parameters["plain"]).ShouldBe(["integer"]);
        parameters["pet"]["anyOf"]![0]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Pet");
        schemas.Components.ShouldNotContainKey(nameof(ConvertedRequest));
    }

    [Fact]
    public async Task GetMethodsAsync_DtoCollections_PreserveNullableItemsInComponentsAndFlattenedParams()
    {
        // Arrange
        var flattened = new ReflectionMethodConventions { UsesSingleObjectParameter = _ => true };

        // Act
        var (methods, _) = await DescribeWithAsync(typeof(SingleObjectTarget<CollectionRequest>), flattened);
        var registry = new OpenRpcSchemaRegistry(TestSerializerOptions.Strict);
        registry.GetSchema(typeof(CollectionRequest));

        // Assert
        var parameters = methods.Single().Params.ToDictionary(param => param.Value!.Name, param => param.Value!.Schema);
        var properties = registry.Components[nameof(CollectionRequest)]!["properties"]!;
        foreach (var schema in new[] { parameters["nullable"], properties["nullable"]! })
        {
            Types(schema["items"]!).ShouldBe(["string", "null"]);
        }

        foreach (var schema in new[] { parameters["lookup"], properties["lookup"]! })
        {
            Types(schema["additionalProperties"]!["items"]!).ShouldBe(["string", "null"]);
        }

        foreach (var schema in new[] { parameters["optional"], properties["optional"]! })
        {
            Types(schema).ShouldBe(["array", "null"]);
            Types(schema["items"]!).ShouldBe(["string", "null"]);
        }

        // A strict collection of the same CLR type continues to reject null items.
        var strict = properties["strict"]!;
        if (strict["$ref"] is not null)
        {
            strict = registry.Components["ListOfString"]!;
        }

        Types(strict["items"]!).ShouldBe(["string"]);
    }

    [Fact]
    public void GetSchema_HoistedNullableCollection_PreservesContainerAndItemNullability()
    {
        // Arrange
        var registry = new OpenRpcSchemaRegistry(TestSerializerOptions.Strict);

        // Act
        registry.GetSchema(typeof(HoistedCollectionRequest));

        // Assert
        var names = registry.Components[nameof(HoistedCollectionRequest)]!["properties"]!["names"]!;
        var branches = names["anyOf"]!.AsArray();
        Types(branches[0]!["items"]!).ShouldBe(["string", "null"]);
        Types(branches[1]!).ShouldBe(["null"]);
        Types(registry.Components["ListOfString"]!["items"]!).ShouldBe(["string"]);
    }

    [Fact]
    public async Task GetMethodsAsync_GenericCollectionContracts_UseTheElementAnnotation()
    {
        // Arrange
        var flattened = new ReflectionMethodConventions { UsesSingleObjectParameter = _ => true };

        // Act
        var (methods, _) = await DescribeWithAsync(typeof(SingleObjectTarget<TaggedCollectionRequest>), flattened);
        var registry = new OpenRpcSchemaRegistry(TestSerializerOptions.Strict);
        registry.GetSchema(typeof(TaggedCollectionRequest));

        // Assert
        var parameters = methods.Single().Params.ToDictionary(param => param.Value!.Name, param => param.Value!.Schema);
        var properties = registry.Components[nameof(TaggedCollectionRequest)]!["properties"]!;
        foreach (var schema in new[] { parameters["strict"], properties["strict"]! })
        {
            Types(schema["items"]!).ShouldBe(["string"]);
        }

        foreach (var schema in new[] { parameters["nullable"], properties["nullable"]! })
        {
            Types(schema["items"]!).ShouldBe(["string", "null"]);
        }

        foreach (var schema in new[] { parameters["lookup"], properties["lookup"]! })
        {
            Types(schema["additionalProperties"]!).ShouldBe(["string", "null"]);
        }

        foreach (var name in new[] { "buffer", "stream" })
        {
            Types(parameters[name]["items"]!).ShouldBe(["string", "null"]);
            Types(properties[name]!["items"]!).ShouldBe(["string", "null"]);
        }
    }

    [Fact]
    public async Task GetMethodsAsync_ExplicitParameterName_IsTransformedToo()
    {
        // Arrange
        var conventions = new ReflectionMethodConventions
        {
            ExplicitParameterName = parameter => parameter.Name == "input" ? "value" : null,
            ParameterNameTransform = name => "p_" + name,
        };

        // Act
        var (methods, _) = await DescribeWithAsync(typeof(RenamedParameter), conventions);

        // Assert
        methods.Single().Params.Select(p => p.Value!.Name).ShouldBe(["p_value", "p_other"]);
    }

    [Fact]
    public void GetPropertySchema_PropertyReferringToItsContainingType_StoresThatTypesComponent()
    {
        // Arrange
        var schemas = new OpenRpcSchemaRegistry(TestSerializerOptions.Strict);

        // Act
        var next = schemas.GetPropertySchema(typeof(Chain), "next")!;
        var missing = schemas.GetPropertySchema(typeof(Chain), "absent");

        // Assert
        next["anyOf"]![0]!["$ref"]!.GetValue<string>().ShouldBe("#/components/schemas/Chain");
        schemas.Components.ShouldContainKey("Chain");
        missing.ShouldBeNull();
    }

    private static async Task<(List<OpenRpcMethod> Methods, OpenRpcSchemaRegistry Schemas)> DescribeWithAsync(Type type, ReflectionMethodConventions conventions)
    {
        var provider = new ReflectionOpenRpcMethodProvider(type, conventions);
        var schemas = new OpenRpcSchemaRegistry(TestSerializerOptions.Strict);
        var context = new OpenRpcMethodProviderContext
        {
            DocumentName = "v1",
            ApplicationServices = new ServiceCollection().BuildServiceProvider(),
            Schemas = schemas,
        };
        return ([.. await provider.GetMethodsAsync(context, CancellationToken.None)], schemas);
    }

    private static async Task<IEnumerable<OpenRpcMethod>> DescribeAllAsync(Type type)
    {
        var provider = new ReflectionOpenRpcMethodProvider(type, (Func<string, string>?)null);
        var context = new OpenRpcMethodProviderContext
        {
            DocumentName = "v1",
            ApplicationServices = new ServiceCollection().BuildServiceProvider(),
            Schemas = new OpenRpcSchemaRegistry(TestSerializerOptions.Strict),
        };
        return await provider.GetMethodsAsync(context, CancellationToken.None);
    }

    private static async Task<OpenRpcMethod> DescribeSingleAsync(Type type) => (await DescribeAllAsync(type)).Single();

    private static string[] Types(JsonNode schema) =>
        schema["type"] is JsonArray types ? [.. types.Select(t => t!.GetValue<string>())] : [schema["type"]!.GetValue<string>()];

    public enum Hue
    {
        Red,
        Blue,
    }

    public sealed class FillsRequest
    {
        public string SetOnly
        {
            set => _ = value;
        }

        public string GetOnly { get; } = string.Empty;

        public string? Settable { get; set; }

        [JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
        public List<string> Populated { get; } = [];

        public required string Required { get; init; }
    }

    public sealed class FillsBound(string name)
    {
        public string Name { get; } = name;
    }

    public sealed class ConvertedRequest
    {
        [JsonConverter(typeof(JsonStringEnumConverter<Hue>))]
        public Hue Color { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<Hue>))]
        public Hue? Shade { get; set; }

        public int Plain { get; set; }

        public Pet? Pet { get; set; }
    }

    public sealed class Chain
    {
        [JsonConverter(typeof(JsonStringEnumConverter<Hue>))]
        public Hue Color { get; set; }

        public Chain? Next { get; set; }
    }

    private sealed record CollectionRequest(List<string> Strict, List<string?> Nullable, List<string?>? Optional, Dictionary<string, string?[]> Lookup);

    private sealed record HoistedCollectionRequest(List<List<string>> A, List<List<string>> B, List<string?>? Names);

    private sealed record TaggedCollectionRequest(
        TaggedList<string, string?> Strict,
        TaggedList<string?, string> Nullable,
        ValueFirstDictionary<string?, string> Lookup,
        ReadOnlyMemory<string?> Buffer,
        IAsyncEnumerable<string?> Stream);

    private sealed class TaggedList<T, TTag> : List<T>;

    private sealed class ValueFirstDictionary<TValue, TKey> : Dictionary<TKey, TValue> where TKey : notnull;

    private sealed class SingleObjectTarget<T>
    {
        public void Call(T request)
        {
        }
    }

    private sealed class RenamedParameter
    {
        public void Call(int input, int other)
        {
        }
    }

    private sealed class OptionalWithoutDefault
    {
        public void Set([Optional] string? hint)
        {
        }
    }

    private sealed class NullableReferences
    {
        public Task<string?> FindAsync(string? name, string value) => Task.FromResult<string?>(name ?? value);

        public Pet? GetPet() => null;

        public string Name() => string.Empty;

        public int? Count() => null;
    }

    private sealed class NullableCollections
    {
        public Task<List<string?>> Echo(List<string?> nullable, List<string> nonNullable) => Task.FromResult(nullable);

        public Dictionary<string, Pet?[]> Lookup() => [];

        public List<Pet?> Recursive() => [];
    }

    private sealed class Nullables
    {
        public void Set(string? name, int? count, string? tag = null)
        {
        }
    }

    private sealed class Plain
    {
        public string Echo(string value) => value;
    }
}
