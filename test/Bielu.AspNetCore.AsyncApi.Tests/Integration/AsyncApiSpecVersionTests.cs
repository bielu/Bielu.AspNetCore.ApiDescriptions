using System.Text.Json;
using Bielu.AspNetCore.AsyncApi.Attributes;
using Bielu.AspNetCore.AsyncApi.Extensions;
using Bielu.AspNetCore.AsyncApi.Services;
using ByteBard.AsyncAPI;
using Json.Schema;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.ApiDescriptions;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Tests.Integration;

/// <summary>
/// <see cref="AsyncApiOptions.SpecVersion"/> declares an earlier minor version than the one the writer targets (a
/// consumer such as Confluent's AsyncAPI tooling may expect <c>2.4.0</c>), and a 2.x document without channels is
/// served with an empty <c>channels</c> object, which the specification requires and allows to be empty.
/// </summary>
public class AsyncApiSpecVersionTests
{
    private const string DocumentName = "spec-version";
    private const string EmptyDocumentName = "spec-version-empty";

    public sealed record StockChanged(string Sku);

    [AsyncApi(DocumentName)]
    public sealed class Channels
    {
        [Channel("stock/changed", Servers = ["broker"])]
        [Message(typeof(StockChanged), MessageId = "stockChanged")]
        [SendOperation(OperationId = "stockChangedOperation")]
        public void StockChangedEvent()
        {
        }
    }

    [Theory]
    [InlineData("json")]
    [InlineData("yaml")]
    public async Task GetAsyncApiDocument_V2WithSpecVersion_DeclaresIt(string format)
    {
        // Act
        var served = await GetServedAsync(DocumentName, "2.4.0", format);

        // Assert
        DeclaredVersion(served, format).ShouldBe("2.4.0");
    }

    [Fact]
    public async Task GetAsyncApiDocument_V3WithSpecVersion_DeclaresIt()
    {
        // Act
        var served = await GetServedAsync(DocumentName, "3.0.0", "json", AsyncApiVersion.AsyncApi3_0);

        // Assert
        DeclaredVersion(served, "json").ShouldBe("3.0.0");
    }

    [Fact]
    public async Task GetAsyncApiDocument_WithoutSpecVersion_DeclaresTheWritersVersion()
    {
        // Act
        var served = await GetServedAsync(DocumentName, specVersion: null, "json");

        // Assert
        DeclaredVersion(served, "json").ShouldBe("2.6.0");
    }

    [Fact]
    public async Task GetAsyncApiDocument_V2WithSpecVersion_ConformsToThatVersionsSchema()
    {
        // Act
        var served = await GetServedAsync(DocumentName, "2.4.0", "json");

        // Assert
        AssertConforms(served, "2.4.0");
    }

    [Fact]
    public async Task GenerateAsync_V2WithSpecVersion_DeclaresIt()
    {
        // Arrange
        await using var app = await StartAppAsync(DocumentName, "2.4.0", AsyncApiVersion.AsyncApi2_0);
        var provider = app.Services.GetRequiredService<IDocumentProvider>();
        using var writer = new StringWriter();

        // Act
        await provider.GenerateAsync(DocumentName, writer);

        // Assert
        DeclaredVersion(writer.ToString(), "json").ShouldBe("2.4.0");
    }

    [Theory]
    [InlineData(AsyncApiVersion.AsyncApi2_0, "3.0.0")]
    [InlineData(AsyncApiVersion.AsyncApi3_0, "2.4.0")]
    [InlineData(AsyncApiVersion.AsyncApi2_0, "2.4")]
    public async Task GetAsyncApiDocumentAsync_SpecVersionOfAnotherMajorOrMalformed_Throws(AsyncApiVersion version, string specVersion)
    {
        // Arrange
        await using var app = await StartAppAsync(DocumentName, specVersion, version);
        var provider = app.Services.GetRequiredKeyedService<IAsyncApiDocumentProvider>(DocumentName);

        // Act & Assert
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => provider.GetAsyncApiDocumentAsync());
        exception.Message.ShouldContain(specVersion);
    }

    [Theory]
    [InlineData("json")]
    [InlineData("yaml")]
    public async Task GetAsyncApiDocument_V2WithoutChannels_ServesEmptyChannels(string format)
    {
        // Act
        var served = await GetServedAsync(EmptyDocumentName, "2.4.0", format);

        // Assert
        if (format == "json")
        {
            using var document = JsonDocument.Parse(served);
            document.RootElement.GetProperty("channels").EnumerateObject().ShouldBeEmpty();
        }
        else
        {
            served.Split('\n').ShouldContain(line => line.TrimEnd() == "channels: { }" || line.TrimEnd() == "channels: {}");
        }
    }

    [Theory]
    [InlineData("2.4.0")]
    [InlineData(null)]
    public async Task GetAsyncApiDocument_V2WithoutChannels_ConformsToOfficialSchema(string? specVersion)
    {
        // Act
        var served = await GetServedAsync(EmptyDocumentName, specVersion, "json");

        // Assert
        AssertConforms(served, specVersion ?? "2.6.0");
    }

    private static async Task<string> GetServedAsync(
        string documentName,
        string? specVersion,
        string format,
        AsyncApiVersion version = AsyncApiVersion.AsyncApi2_0)
    {
        await using var app = await StartAppAsync(documentName, specVersion, version);
        var route = format == "yaml"
            ? $"/asyncapi/{documentName}.yaml"
            : AsyncApiGeneratorConstants.DefaultAsyncApiRoute.Replace("{documentName}", documentName);
        using var response = await app.GetTestClient().GetAsync(route);
        var body = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.ShouldBeTrue(body);
        return body;
    }

    private static async Task<WebApplication> StartAppAsync(string documentName, string? specVersion, AsyncApiVersion version)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAsyncApi(documentName, options =>
        {
            options.AsyncApiVersion = version;
            options.SpecVersion = specVersion;
            options.AddServer("broker", "localhost:9092", "kafka");
            options.WithInfo("Spec version test", "1.0.0");
            if (documentName == EmptyDocumentName)
            {
                // Attribute channels without a document name join every document; matching none leaves it empty.
                options.AddIncludedChannel("matches-no-channel");
            }
        });

        var app = builder.Build();
        app.MapAsyncApi();
        app.MapAsyncApi("/asyncapi/{documentName}.yaml");
        await app.StartAsync();
        return app;
    }

    private static string? DeclaredVersion(string served, string format)
    {
        if (format == "json")
        {
            using var document = JsonDocument.Parse(served);
            return document.RootElement.GetProperty("asyncapi").GetString();
        }

        var line = served.Split('\n').First(l => l.StartsWith("asyncapi:", StringComparison.Ordinal));
        return line["asyncapi:".Length..].Trim().Trim('\'', '"');
    }

    private static void AssertConforms(string served, string schemaVersion)
    {
        using var document = JsonDocument.Parse(served);
        var path = Path.Combine(AppContext.BaseDirectory, "Conformance", "asyncapi", $"{schemaVersion}.json");
        var result = JsonSchema.FromText(File.ReadAllText(path)).Evaluate(
            document.RootElement,
            new EvaluationOptions { OutputFormat = OutputFormat.List });

        result.IsValid.ShouldBeTrue(string.Join(
            Environment.NewLine,
            (result.Details ?? [])
                // A failed "if" only selects which branch applies; it is not a validation error.
                .Where(detail => detail.Errors is { Count: > 0 } && !detail.EvaluationPath.ToString().Split('/').Contains("if"))
                .SelectMany(detail => detail.Errors!.Select(error => $"{detail.InstanceLocation} [{error.Key}] {error.Value}"))));
    }
}
