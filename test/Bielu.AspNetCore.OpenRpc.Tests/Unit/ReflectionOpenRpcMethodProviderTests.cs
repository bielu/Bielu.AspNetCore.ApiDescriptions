using System.Runtime.InteropServices;
using System.Text.Json;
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

    private static string[] Types(System.Text.Json.Nodes.JsonNode schema) =>
        schema["type"]!.AsArray().Select(t => t!.GetValue<string>()).ToArray();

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
