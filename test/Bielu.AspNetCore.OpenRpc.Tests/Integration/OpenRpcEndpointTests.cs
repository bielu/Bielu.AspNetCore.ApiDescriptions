using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bielu.AspNetCore.OpenRpc.Extensions;
using Bielu.AspNetCore.OpenRpc.Services;
using Bielu.AspNetCore.OpenRpc.Tests.Fixtures;
using Bielu.AspNetCore.OpenRpc.Transformers;
using Bielu.OpenRpc.Models;
using Bielu.OpenRpc.Readers;
using Bielu.OpenRpc.Validation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.ApiDescriptions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.OpenRpc.Tests.Integration;

public class OpenRpcEndpointTests
{
    private static async Task<WebApplication> CreateAppAsync(
        Action<OpenRpcOptions>? configure = null,
        Action<WebApplication>? map = null,
        string documentName = "v1")
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = "CalculatorApp" });
        builder.WebHost.UseTestServer();
        builder.Host.UseDefaultServiceProvider(o => o.ValidateScopes = true);
        builder.Services.AddScoped<ScopedDependency>();
        builder.Services.AddScoped<AsyncOnlyDisposable>();
        builder.Services.AddOpenRpc(documentName, options =>
        {
            options.AddMethods<Calculator>();
            configure?.Invoke(options);
        });

        var app = builder.Build();
        if (map is null)
        {
            app.MapOpenRpc();
        }
        else
        {
            map(app);
        }

        await app.StartAsync();
        return app;
    }

    [Fact]
    public async Task MapOpenRpc_ServesValidJsonDocument()
    {
        // Arrange
        await using var app = await CreateAppAsync();

        // Act
        var response = await app.GetTestClient().GetAsync("/openrpc/v1.json");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
        var read = OpenRpcStringReader.Read(await response.Content.ReadAsStringAsync());
        read.Diagnostics.ShouldBeEmpty();
        var document = read.Document!;
        document.OpenRpc.ShouldBe("1.4.0");
        document.Info.Title.ShouldBe("CalculatorApp | v1");
        document.Info.Version.ShouldBe("1.0.0");
        document.Methods.Count.ShouldBe(8);
        document.Components!.Schemas!.Keys.ShouldBe(["Pet", "ListOfPet", "PageOfPet"], ignoreOrder: true);
        OpenRpcValidator.Validate(document).ShouldBeEmpty();
    }

    [Fact]
    public async Task MapOpenRpc_YamlRoute_ServesYaml()
    {
        // Arrange
        await using var app = await CreateAppAsync(map: a => a.MapOpenRpc("/openrpc/{documentName}.yaml"));

        // Act
        var response = await app.GetTestClient().GetAsync("/openrpc/v1.yaml");

        // Assert
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/yaml");
        var read = OpenRpcStringReader.Read(await response.Content.ReadAsStringAsync());
        read.Diagnostics.ShouldBeEmpty();
        read.Document!.Methods.Count.ShouldBe(8);
    }

    [Fact]
    public async Task MapOpenRpc_DocumentNameIsCaseInsensitive()
    {
        // Arrange
        await using var app = await CreateAppAsync(documentName: "Calc");

        // Act
        var response = await app.GetTestClient().GetAsync("/openrpc/CALC.json");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task MapOpenRpc_UnknownDocument_Returns404()
    {
        // Arrange
        await using var app = await CreateAppAsync();

        // Act
        var response = await app.GetTestClient().GetAsync("/openrpc/missing.json");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MapOpenRpc_MatchingETag_Returns304()
    {
        // Arrange
        await using var app = await CreateAppAsync();
        var client = app.GetTestClient();
        var first = await client.GetAsync("/openrpc/v1.json");
        var request = new HttpRequestMessage(HttpMethod.Get, "/openrpc/v1.json");
        request.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(first.Headers.ETag!.Tag, isWeak: true));

        // Act
        var second = await client.SendAsync(request);

        // Assert
        second.StatusCode.ShouldBe(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task MapOpenRpc_InvalidDocument_ReturnsProblem()
    {
        // Arrange
        await using var app = await CreateAppAsync(options => options.AddMethod(new OpenRpcMethod { Name = "Add", Params = [] }));

        // Act
        var response = await app.GetTestClient().GetAsync("/openrpc/v1.json");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var exception = await Should.ThrowAsync<OpenRpcDocumentValidationException>(() =>
            app.Services.GetRequiredKeyedService<IOpenRpcDocumentProvider>("v1").GetOpenRpcDocumentAsync());
        exception.Errors.Single().Path.ShouldBe("/methods/8/name");
        exception.DocumentName.ShouldBe("v1");
    }

    [Fact]
    public async Task MapOpenRpc_EmptySerializedDocument_ReturnsProblem()
    {
        // Arrange
        await using var app = await CreateAppAsync(options => options.AddSerializedDocumentTransformer((_, _, _) => ValueTask.FromResult(" ")));

        // Act
        var response = await app.GetTestClient().GetAsync("/openrpc/v1.json");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task Options_InfoServersAndTransformers_AreApplied()
    {
        // Arrange
        var serializedFormats = new List<OpenRpcDocumentFormat>();
        await using var app = await CreateAppAsync(options => options
            .WithInfo("Calculator", "2.0.0")
            .AddServer("ws://localhost/rpc")
            .AddDocumentTransformer<DescribingTransformer>()
            .AddSerializedDocumentTransformer((document, context, _) =>
            {
                serializedFormats.Add(context.Format);
                context.ApplicationServices.GetRequiredService<ScopedDependency>();
                var node = JsonNode.Parse(document)!;
                node["x-served"] = true;
                return ValueTask.FromResult(node.ToJsonString());
            }));

        // Act
        var json = JsonNode.Parse(await app.GetTestClient().GetStringAsync("/openrpc/v1.json"))!;

        // Assert
        json["info"]!["title"]!.GetValue<string>().ShouldBe("Calculator");
        json["info"]!["description"]!.GetValue<string>().ShouldBe("Described by a transformer.");
        json["servers"]![0]!["url"]!.GetValue<string>().ShouldBe("ws://localhost/rpc");
        json["x-served"]!.GetValue<bool>().ShouldBeTrue();
        serializedFormats.ShouldBe([OpenRpcDocumentFormat.Json]);
    }

    [Fact]
    public async Task DocumentTransformer_ThatThrows_DoesNotChangeTheOptions()
    {
        // Arrange
        var calls = 0;
        await using var app = await CreateAppAsync(options => options
            .WithInfo("Calculator", "1.0.0")
            .AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Changed";
                return ++calls == 1 ? throw new InvalidOperationException("first try") : Task.CompletedTask;
            }));
        var provider = app.Services.GetRequiredKeyedService<IOpenRpcDocumentProvider>("v1");

        // Act
        await Should.ThrowAsync<InvalidOperationException>(() => provider.GetOpenRpcDocumentAsync());
        var document = await provider.GetOpenRpcDocumentAsync();

        // Assert
        document.Info.Title.ShouldBe("Changed");
        app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<OpenRpcOptions>>().Get("v1").Info!.Title.ShouldBe("Calculator");
        (await provider.GetOpenRpcDocumentAsync()).ShouldBeSameAs(document);
    }

    [Fact]
    public async Task BuildTime_ListsAndWritesTheDocument()
    {
        // Arrange
        await using var app = await CreateAppAsync(options =>
        {
            options.BuildTimeDocumentName = "calculator";
            options.AddSerializedDocumentTransformer((document, context, _) =>
            {
                context.ApplicationServices.GetRequiredService<ScopedDependency>();
                return ValueTask.FromResult(document);
            });
        });
        var provider = app.Services.GetRequiredService<IDocumentProvider>();

        // Act
        var names = provider.GetDocumentNames().ToList();
        using var writer = new StringWriter();
        await provider.GenerateAsync(names.Single(), writer);

        // Assert
        names.ShouldBe(["calculator"]);
        OpenRpcStringReader.Read(writer.ToString()).Document!.Methods.Count.ShouldBe(8);
    }

    [Fact]
    public async Task BuildTime_TransformerUsingAsyncOnlyDisposableService_Succeeds()
    {
        // Arrange
        await using var app = await CreateAppAsync(options => options.AddSerializedDocumentTransformer((document, context, _) =>
        {
            context.ApplicationServices.GetRequiredService<AsyncOnlyDisposable>();
            return ValueTask.FromResult(document);
        }));
        var provider = app.Services.GetRequiredService<IDocumentProvider>();
        using var writer = new StringWriter();

        // Act
        await provider.GenerateAsync("v1", writer);

        // Assert
        OpenRpcStringReader.Read(writer.ToString()).HasErrors.ShouldBeFalse();
    }

    [Fact]
    public async Task DocumentTransformer_WithScopedDependency_IsResolvedInAScope()
    {
        // Arrange
        await using var app = await CreateAppAsync(options => options.AddDocumentTransformer<ScopedDependencyTransformer>());

        // Act
        var json = JsonNode.Parse(await app.GetTestClient().GetStringAsync("/openrpc/v1.json"))!;

        // Assert
        json["info"]!["description"]!.GetValue<string>().ShouldBe("Scoped.");
    }

    [Fact]
    public async Task SerializerOptions_WithoutResolver_AreCopiedAndGetOne()
    {
        // Arrange
        var serializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        await using var app = await CreateAppAsync(options => options.SerializerOptions = serializerOptions);

        // Act
        var document = await app.Services.GetRequiredKeyedService<IOpenRpcDocumentProvider>("v1").GetOpenRpcDocumentAsync();

        // Assert
        document.Methods.Count.ShouldBe(8);
        serializerOptions.IsReadOnly.ShouldBeFalse();
        serializerOptions.TypeInfoResolver.ShouldBeNull();
    }

    [Fact]
    public async Task Discovery_FromRootProvider_GivesTransformersAScope()
    {
        // Arrange
        await using var app = await CreateAppAsync(options => options.AddSerializedDocumentTransformer((document, context, _) =>
        {
            context.ApplicationServices.GetRequiredService<ScopedDependency>();
            return ValueTask.FromResult(document);
        }));

        // Act
        var discovered = await app.Services.GetOpenRpcDiscoveryDocumentAsync();

        // Assert
        discovered["methods"]!.AsArray().Count.ShouldBe(8);
    }

    [Fact]
    public async Task Discovery_ReturnsTheServedDocument()
    {
        // Arrange
        await using var app = await CreateAppAsync(options => options.AddSerializedDocumentTransformer((document, _, _) =>
        {
            var node = JsonNode.Parse(document)!;
            node["x-discovered"] = true;
            return ValueTask.FromResult(node.ToJsonString());
        }));

        // Act
        var discovered = await app.Services.GetOpenRpcDiscoveryDocumentAsync();

        // Assert
        discovered["x-discovered"]!.GetValue<bool>().ShouldBeTrue();
        discovered["methods"]!.AsArray().Count.ShouldBe(8);
        OpenRpcDiscoveryExtensions.DiscoverMethodName.ShouldBe("rpc.discover");
    }

    [Fact]
    public async Task Discovery_ThrowsForUnknownDocumentOrNullArguments()
    {
        // Arrange
        await using var app = await CreateAppAsync();

        // Act & Assert
        await Should.ThrowAsync<InvalidOperationException>(() => app.Services.GetOpenRpcDiscoveryDocumentAsync("missing"));
        await Should.ThrowAsync<ArgumentNullException>(() => ((IServiceProvider)null!).GetOpenRpcDiscoveryDocumentAsync());
        await Should.ThrowAsync<ArgumentException>(() => app.Services.GetOpenRpcDiscoveryDocumentAsync(" "));
    }

    [Fact]
    public void MapOpenRpc_ThrowsForInvalidArguments()
    {
        Should.Throw<ArgumentNullException>(() => ((Microsoft.AspNetCore.Routing.IEndpointRouteBuilder)null!).MapOpenRpc());
    }

    [Fact]
    public async Task AddOpenRpc_DefaultOverloads_RegisterV1()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddOpenRpc();
        services.AddOpenRpc(options => options.WithInfo("T", "1"));
        await using var provider = services.BuildServiceProvider();

        // Assert
        provider.GetKeyedService<IOpenRpcDocumentProvider>("v1").ShouldNotBeNull();
        (await provider.GetRequiredKeyedService<IOpenRpcDocumentProvider>("v1").GetOpenRpcDocumentAsync()).Info.Title.ShouldBe("T");
    }

    public sealed class ScopedDependency;

    public sealed class AsyncOnlyDisposable : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class ScopedDependencyTransformer(ScopedDependency dependency) : IOpenRpcDocumentTransformer
    {
        public Task TransformAsync(OpenRpcDocument document, OpenRpcDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(dependency);
            document.Info.Description = "Scoped.";
            return Task.CompletedTask;
        }
    }

    private sealed class DescribingTransformer : IOpenRpcDocumentTransformer
    {
        public Task TransformAsync(OpenRpcDocument document, OpenRpcDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            document.Info.Description = "Described by a transformer.";
            return Task.CompletedTask;
        }
    }
}
