using System.Text.Json.Nodes;
using Bielu.AspNetCore.OpenRpc.Attributes;
using Bielu.AspNetCore.OpenRpc.Extensions;
using Bielu.AspNetCore.OpenRpc.Services;
using Bielu.OpenRpc.Models;
using Bielu.OpenRpc.Validation;
using Microsoft.Extensions.DependencyInjection;
using Nerdbank.Streams;
using Newtonsoft.Json.Linq;
using Shouldly;
using StreamJsonRpc;
using Xunit;

namespace Bielu.AspNetCore.OpenRpc.StreamJsonRpc.Tests;

public class StreamJsonRpcAdapterTests
{
    private static readonly JsonRpcTargetOptions CamelCase = new()
    {
        MethodNameTransform = CommonMethodNameTransforms.CamelCase,
        ParameterNameTransform = CommonMethodNameTransforms.CamelCase,
    };

    private static ServiceProvider CreateServices(JsonRpcTargetOptions? targetOptions, Action<OpenRpcOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddOpenRpc(options =>
        {
            options.WithInfo("Calculator", "1.0.0").AddStreamJsonRpcTarget<Calculator>(targetOptions);
            configure?.Invoke(options);
        });
        return services.BuildServiceProvider();
    }

    private static async Task<OpenRpcDocument> DescribeAsync(JsonRpcTargetOptions? targetOptions)
    {
        await using var services = CreateServices(targetOptions);
        return await services.GetRequiredKeyedService<IOpenRpcDocumentProvider>("v1").GetOpenRpcDocumentAsync();
    }

    private static Dictionary<string, OpenRpcMethod> ByName(OpenRpcDocument document) =>
        document.Methods.ToDictionary(m => m.Value!.Name, m => m.Value!);

    /// <summary>Connects a client to a server exposing <see cref="Calculator"/> as <paramref name="targetOptions"/> say.</summary>
    private static (JsonRpc Client, JsonRpc Server) Connect(
        IServiceProvider services, JsonRpcTargetOptions? targetOptions, Func<IJsonRpcMessageFormatter>? formatter = null)
    {
        var (serverStream, clientStream) = FullDuplexStream.CreatePair();
        var server = new JsonRpc(new HeaderDelimitedMessageHandler(serverStream, formatter?.Invoke() ?? new JsonMessageFormatter()));
        server.AddLocalRpcTarget(new Calculator(), targetOptions ?? new JsonRpcTargetOptions());
        server.AddOpenRpcDiscovery(services);
        server.StartListening();
        var client = new JsonRpc(new HeaderDelimitedMessageHandler(clientStream, formatter?.Invoke() ?? new JsonMessageFormatter()));
        client.StartListening();
        return (client, server);
    }

    [Fact]
    public async Task AddStreamJsonRpcTarget_DescribesStreamJsonRpcNames()
    {
        // Act
        var document = await DescribeAsync(null);

        // Assert
        ByName(document).Keys.ShouldBe(["Add", "math.multiply", "Find", "Search"]);
        OpenRpcValidator.Validate(document).ShouldBeEmpty();
    }

    [Fact]
    public async Task AddStreamJsonRpcTarget_AppliesTargetOptionTransforms()
    {
        // Act
        var methods = ByName(await DescribeAsync(CamelCase));

        // Assert
        methods.Keys.ShouldBe(["add", "math.multiply", "find", "search"]);
        methods["add"].Params.Select(p => p.Value!.Name).ShouldBe(["leftOperand", "rightOperand"]);
    }

    [Fact]
    public async Task AddStreamJsonRpcTarget_SingleObjectParameter_DescribesItsPropertiesByName()
    {
        // Act
        var search = ByName(await DescribeAsync(null))["Search"];

        // Assert
        search.ParamStructure.ShouldBe(OpenRpcParamStructure.ByName);
        search.Params.Select(p => (p.Value!.Name, p.Value.Required)).ShouldBe([("text", (bool?)true), ("limit", null), ("category", null)]);
        search.Params[0].Value!.Schema["type"]!.GetValue<string>().ShouldBe("string");
        search.Params[2].Value!.Schema["type"]!.AsArray().Select(t => t!.GetValue<string>()).ShouldBe(["string", "null"]);
    }

    [Fact]
    public async Task AddStreamJsonRpcTarget_NamedArgumentsOnly_IsByName()
    {
        // Act
        var find = ByName(await DescribeAsync(null))["Find"];

        // Assert
        // 'filter' may be null, but StreamJsonRpc still requires it, as it has no default value.
        find.ParamStructure.ShouldBe(OpenRpcParamStructure.ByName);
        find.Params.Select(p => (p.Value!.Name, p.Value.Required)).ShouldBe([("filter", (bool?)true), ("query", true), ("page", null)]);
        find.Params[0].Value!.Schema["type"]!.AsArray().Select(t => t!.GetValue<string>()).ShouldBe(["string", "null"]);
        find.Params[1].Value!.Schema["type"]!.GetValue<string>().ShouldBe("string");
    }

    [Fact]
    public async Task AddStreamJsonRpcTarget_TargetOptionsApplyToEveryMethod()
    {
        // Act
        var methods = ByName(await DescribeAsync(new JsonRpcTargetOptions { ClientRequiresNamedArguments = true }));

        // Assert
        methods.Values.ShouldAllBe(m => m.ParamStructure == OpenRpcParamStructure.ByName);
    }

    [Fact]
    public async Task DescribedNames_AreTheNamesStreamJsonRpcDispatches()
    {
        // Arrange
        await using var services = CreateServices(CamelCase);
        var (client, server) = Connect(services, CamelCase);
        using var _ = client;
        using var __ = server;

        // Act
        var sum = await client.InvokeAsync<int>("add", 2, 3);
        var product = await client.InvokeAsync<int>("math.multiply", 2, 3);
        var found = await client.InvokeWithParameterObjectAsync<string>("find", new { filter = "cats", query = "pets" });
        var searched = await client.InvokeWithParameterObjectAsync<int>("search", new { text = "pets", limit = 7 });

        // Assert
        sum.ShouldBe(5);
        product.ShouldBe(6);
        found.ShouldBe("pets:cats:1");
        await Should.ThrowAsync<RemoteMethodNotFoundException>(() => client.InvokeWithParameterObjectAsync<string>("find", new { query = "pets" }));
        searched.ShouldBe(7);
        await Should.ThrowAsync<RemoteMethodNotFoundException>(() => client.InvokeAsync<int>("hidden"));
    }

    private static readonly JsonRpcTargetOptions Prefixed = new()
    {
        MethodNameTransform = name => "api." + name,
        ParameterNameTransform = name => "p_" + name,
    };

    [Fact]
    public async Task AddStreamJsonRpcTarget_NamesMethodsAndParamsAsStreamJsonRpcDoes()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddOpenRpc(options => options.WithInfo("Renamed", "1.0.0").AddStreamJsonRpcTarget<Renamed>(Prefixed));
        await using var provider = services.BuildServiceProvider();

        // Act
        var document = await provider.GetRequiredKeyedService<IOpenRpcDocumentProvider>("v1").GetOpenRpcDocumentAsync();

        // Assert
        var methods = ByName(document);
        methods.Keys.ShouldBe(["api.sum", "api.Other", "api.isum", "api.Negate", "api.ibase"], ignoreOrder: true);
        methods["api.Negate"].Params.Single().Value!.Name.ShouldBe("p_value");
        methods["api.isum"].Params.Select(p => p.Value!.Name).ShouldBe(["p_a", "p_b"]);
    }

    [Fact]
    public async Task DescribedMethodsAndParams_AreTheOnesStreamJsonRpcDispatches()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddOpenRpc(options => options.WithInfo("Renamed", "1.0.0").AddStreamJsonRpcTarget<Renamed>(Prefixed));
        await using var provider = services.BuildServiceProvider();
        var document = await provider.GetRequiredKeyedService<IOpenRpcDocumentProvider>("v1").GetOpenRpcDocumentAsync();
        var (serverStream, clientStream) = FullDuplexStream.CreatePair();
        using var server = new JsonRpc(serverStream);
        server.AddLocalRpcTarget(new Renamed(), Prefixed);
        server.StartListening();
        using var client = new JsonRpc(clientStream);
        client.StartListening();

        // Act
        var results = new Dictionary<string, int>();
        foreach (var method in ByName(document).Values)
        {
            var arguments = method.Params.ToDictionary(p => p.Value!.Name, object? (_) => 2);
            results[method.Name] = await client.InvokeWithParameterObjectAsync<int>(method.Name, arguments);
        }

        // Assert
        results.ShouldBe(new Dictionary<string, int>
        {
            ["api.sum"] = 4,
            ["api.Other"] = 1,
            ["api.isum"] = 4,
            ["api.Negate"] = -2,
            ["api.ibase"] = 3,
        }, ignoreOrder: true);
        await Should.ThrowAsync<RemoteMethodNotFoundException>(() => client.InvokeAsync<int>("api.IHidden"));
        await Should.ThrowAsync<RemoteMethodNotFoundException>(() => client.InvokeAsync<int>("api.orpc"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddOpenRpcDiscovery_KeepsNumbersExact(bool systemTextJson)
    {
        // Arrange
        await using var services = CreateServices(null, options => options.AddSerializedDocumentTransformer((json, _, _) =>
        {
            var document = JsonNode.Parse(json)!;
            document["x-big"] = JsonNode.Parse("18446744073709551615");
            document["x-precise"] = JsonNode.Parse("0.1234567890123456789012345678");
            return ValueTask.FromResult(document.ToJsonString());
        }));
        // The Newtonsoft.Json client reads fractions as decimals, so the test sees what the server wrote.
        var (client, server) = Connect(services, null, systemTextJson ? () => new SystemTextJsonFormatter() : DecimalReadingFormatter);
        using var _ = client;
        using var __ = server;
        var expected = await services.GetOpenRpcDiscoveryDocumentAsync();

        // Act
        var discovered = systemTextJson
            ? await client.InvokeAsync<JsonNode>(OpenRpcDiscoveryExtensions.DiscoverMethodName)
            : JsonNode.Parse((await client.InvokeAsync<JToken>(OpenRpcDiscoveryExtensions.DiscoverMethodName)).ToString());

        // Assert
        discovered!["x-big"]!.ToJsonString().ShouldBe("18446744073709551615");
        discovered["x-precise"]!.ToJsonString().ShouldBe("0.1234567890123456789012345678");
        JsonNode.DeepEquals(discovered, expected).ShouldBeTrue();
    }

    [Fact]
    public async Task AddOpenRpcDiscovery_ReturnsTheServedDocument_WithNewtonsoftFormatter()
    {
        // Arrange
        await using var services = CreateServices(null);
        var (client, server) = Connect(services, null);
        using var _ = client;
        using var __ = server;
        var expected = await services.GetOpenRpcDiscoveryDocumentAsync();

        // Act
        var discovered = await client.InvokeAsync<JToken>(OpenRpcDiscoveryExtensions.DiscoverMethodName);

        // Assert
        JsonNode.DeepEquals(JsonNode.Parse(discovered.ToString()), expected).ShouldBeTrue();
    }

    [Fact]
    public async Task AddOpenRpcDiscovery_ReturnsTheServedDocument_WithSystemTextJsonFormatter()
    {
        // Arrange
        await using var services = CreateServices(null);
        var (client, server) = Connect(services, null, () => new SystemTextJsonFormatter());
        using var _ = client;
        using var __ = server;
        var expected = await services.GetOpenRpcDiscoveryDocumentAsync();

        // Act
        var discovered = await client.InvokeAsync<JsonNode>(OpenRpcDiscoveryExtensions.DiscoverMethodName);

        // Assert
        JsonNode.DeepEquals(discovered, expected).ShouldBeTrue();
    }

    [Fact]
    public void ToPlainObject_KeepsEveryJsonValueKind()
    {
        // Arrange
        var node = JsonNode.Parse("""{ "a": [1, 1.5, "s", true, false, null, 18446744073709551615], "o": {} }""");

        // Act
        var plain = (Dictionary<string, object?>)OpenRpcDiscoveryJsonRpcExtensions.ToPlainObject(node)!;

        // Assert
        ((List<object?>)plain["a"]!).ShouldBe([1L, 1.5, "s", true, false, null, ulong.MaxValue]);
        ((List<object?>)plain["a"]!)[6].ShouldBeOfType<ulong>();
        ((Dictionary<string, object?>)plain["o"]!).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, "1e400")]
    [InlineData(true, "1e400")]
    [InlineData(false, "1e-400")]
    [InlineData(true, "1e-400")]
    [InlineData(false, "1e-2147483649")]
    [InlineData(true, "1e-2147483649")]
    [InlineData(false, "-1E+99999999999999999999")]
    [InlineData(true, "-1E+99999999999999999999")]
    public async Task AddOpenRpcDiscovery_NumberBeyondDouble_IsReturnedAsItsText(bool systemTextJson, string number)
    {
        // Arrange
        await using var services = CreateServices(null, options => options.AddSerializedDocumentTransformer((json, _, _) =>
        {
            var document = JsonNode.Parse(json)!;
            document["x-huge"] = JsonNode.Parse(number);
            return ValueTask.FromResult(document.ToJsonString());
        }));
        var (client, server) = Connect(services, null, systemTextJson ? () => new SystemTextJsonFormatter() : null);
        using var _ = client;
        using var __ = server;

        // Act
        var discovered = systemTextJson
            ? await client.InvokeAsync<JsonNode>(OpenRpcDiscoveryExtensions.DiscoverMethodName)
            : JsonNode.Parse((await client.InvokeAsync<JToken>(OpenRpcDiscoveryExtensions.DiscoverMethodName)).ToString());

        // Assert
        discovered!["x-huge"]!.GetValue<string>().ShouldBe(number);
        discovered["openrpc"]!.GetValue<string>().ShouldNotBeNullOrEmpty();
    }

    private static JsonMessageFormatter DecimalReadingFormatter()
    {
        var formatter = new JsonMessageFormatter();
        formatter.JsonSerializer.FloatParseHandling = Newtonsoft.Json.FloatParseHandling.Decimal;
        return formatter;
    }

    [Theory]
    [InlineData("1.5", typeof(double))]
    [InlineData("0.1", typeof(double))]
    [InlineData("1e400", typeof(string))]
    [InlineData("-1E+400", typeof(string))]
    [InlineData("1e-400", typeof(string))]
    [InlineData("-1e-2147483649", typeof(string))]
    [InlineData("1e2147483648", typeof(string))]
    [InlineData("0.0", typeof(double))]
    [InlineData("5e-324", typeof(double))]
    [InlineData("-2.50E-3", typeof(double))]
    [InlineData("0.1234567890123456789012345678", typeof(decimal))]
    [InlineData("-1234567890.123456789", typeof(decimal))]
    [InlineData("0.12345678901234567890123456789012345", typeof(double))]
    public void ToPlainObject_Fractions_UseDecimalOnlyWhereDoubleChangesTheValue(string json, Type expected)
    {
        // Act
        var plain = OpenRpcDiscoveryJsonRpcExtensions.ToPlainObject(JsonNode.Parse(json));

        // Assert
        plain.ShouldBeOfType(expected);
        if (expected == typeof(decimal))
        {
            ((decimal)plain!).ToString(System.Globalization.CultureInfo.InvariantCulture).ShouldBe(json);
        }
        else if (expected == typeof(string))
        {
            plain.ShouldBe(json);
        }
    }

    [Fact]
    public void Extensions_ThrowForInvalidArguments()
    {
        using var jsonRpc = new JsonRpc(FullDuplexStream.CreatePair().Item1);
        var services = new ServiceCollection().BuildServiceProvider();
        Should.Throw<ArgumentNullException>(() => ((OpenRpcOptions)null!).AddStreamJsonRpcTarget<Calculator>());
        Should.Throw<ArgumentNullException>(() => ((JsonRpc)null!).AddOpenRpcDiscovery(services));
        Should.Throw<ArgumentNullException>(() => jsonRpc.AddOpenRpcDiscovery(null!));
        Should.Throw<ArgumentException>(() => jsonRpc.AddOpenRpcDiscovery(services, " "));
    }

    public sealed record SearchRequest
    {
        public required string Text { get; init; }

        public int Limit { get; init; } = 10;

        public string? Category { get; init; }
    }

    public interface IRenamed
    {
        [JsonRpcMethod("isum")]
        int ISum(int a, int b);

        [JsonRpcIgnore]
        int IHidden();

        [JsonRpcMethod("ibase")]
        int IBase(int value);
    }

    public class RenamedBase
    {
        public int IBase(int value) => value + 1;
    }

    public sealed class Renamed : RenamedBase, IRenamed
    {
        [JsonRpcMethod("sum")]
        public int Sum(int a, int b) => a + b;

        [OpenRpcMethod("orpc")]
        public int Other() => 1;

        public int ISum(int a, int b) => a + b;

        public int IHidden() => 0;

        public int Negate([JsonRpcParameter("value")] int input) => -input;
    }

    public sealed class Calculator
    {
        public int Add(int leftOperand, int rightOperand) => leftOperand + rightOperand;

        [JsonRpcMethod("math.multiply")]
        public int Multiply(int a, int b) => a * b;

        [JsonRpcMethod(ClientRequiresNamedArguments = true)]
        public string Find(string? filter, string query, int page = 1) => $"{query}:{filter}:{page}";

        [JsonRpcMethod(UseSingleObjectParameterDeserialization = true)]
        [OpenRpcError(400, "Bad search.")]
        public int Search(SearchRequest request) => request.Limit;

        [JsonRpcIgnore]
        public int Hidden() => 0;
    }
}
