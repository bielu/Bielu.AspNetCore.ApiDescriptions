using System.Text.Json.Nodes;
using Bielu.Arazzo;
using Bielu.Arazzo.SourceResolvers;
using Bielu.AspNetCore.Arazzo.Extensions;
using Bielu.AspNetCore.Arazzo.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.Arazzo.Tests.Integration;

/// <summary>
/// Startup validation of a step against a self-wired OpenAPI source has to agree with the document the app serves,
/// where other tools look the step up: OpenAPI 3.2 keeps QUERY and other methods where 3.1 has no place for them.
/// </summary>
public class OpenApiServedVersionTests
{
    public static TheoryData<OpenApiSpecVersion, string, bool> OperationPathCases()
    {
        var cases = new TheoryData<OpenApiSpecVersion, string, bool>
        {
            { OpenApiSpecVersion.OpenApi3_0, "GET", true },
            { OpenApiSpecVersion.OpenApi3_1, "GET", true },
            { OpenApiSpecVersion.OpenApi3_1, "QUERY", false },
            { OpenApiSpecVersion.OpenApi3_1, "COPY", false },
        };
#if NET11_0_OR_GREATER
        cases.Add(OpenApiSpecVersion.OpenApi3_2, "GET", true);
        cases.Add(OpenApiSpecVersion.OpenApi3_2, "QUERY", true);
        cases.Add(OpenApiSpecVersion.OpenApi3_2, "COPY", true);
        cases.Add(OpenApiSpecVersion.OpenApi3_2, "copy", true);
#endif
        return cases;
    }

    [Theory]
    [MemberData(nameof(OperationPathCases))]
    public async Task OperationPath_PassesStartupValidationOnlyWhenItResolvesInTheServedDocument(
        OpenApiSpecVersion version, string httpMethod, bool expected)
    {
        // Arrange
        void Step(ArazzoStepBuilder step) => step.OperationPath("orders", "/orders", httpMethod);
        using var unvalidated = await BuildHostAsync(version, httpMethod, Step, validate: false);
        var client = unvalidated.GetTestClient();
        var openApi = JsonNode.Parse(await client.GetStringAsync("/openapi/v1.json"))!;
        var arazzo = JsonNode.Parse(await client.GetStringAsync("/arazzo/v1.json"))!;
        var operationPath = arazzo["workflows"]![0]!["steps"]![0]!["operationPath"]!.GetValue<string>();

        // Act
        var started = await StartsAsync(version, httpMethod, Step);

        // Assert
        ResolvesInServedDocument(openApi, operationPath).ShouldBe(expected, operationPath);
        started.ShouldBe(expected, operationPath);
    }

#if NET11_0_OR_GREATER
    [Theory]
    [InlineData(OpenApiSpecVersion.OpenApi3_2, "QUERY", true)]
    [InlineData(OpenApiSpecVersion.OpenApi3_2, "COPY", true)]
    [InlineData(OpenApiSpecVersion.OpenApi3_1, "QUERY", false)]
    public async Task Operation_PassesStartupValidationOnlyWhenTheServedDocumentHasIt(
        OpenApiSpecVersion version, string httpMethod, bool expected)
    {
        // Act
        var started = await StartsAsync(version, httpMethod, step => step.Operation("orderOperation"));

        // Assert
        started.ShouldBe(expected);
    }
#endif

    private static async Task<bool> StartsAsync(OpenApiSpecVersion version, string httpMethod, Action<ArazzoStepBuilder> configureStep)
    {
        try
        {
            using var host = await BuildHostAsync(version, httpMethod, configureStep, validate: true);
            return true;
        }
        catch (Validation.ArazzoStartupValidationException)
        {
            return false;
        }
    }

    private static bool ResolvesInServedDocument(JsonNode openApi, string operationPath)
    {
        var workspace = new ArazzoWorkspace();
        workspace.RegisterResolver(new OpenApiJsonSourceResolver());
        workspace.RegisterDocument("orders", "openapi", openApi);
        return workspace.TryResolveOperationPath("orders", operationPath[(operationPath.IndexOf('#') + 1)..], out _);
    }

    private static async Task<IHost> BuildHostAsync(
        OpenApiSpecVersion version, string httpMethod, Action<ArazzoStepBuilder> configureStep, bool validate)
    {
        var builder = Host.CreateDefaultBuilder()
            .ConfigureWebHostDefaults(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.ConfigureServices(services =>
                {
                    services.AddOpenApi("v1", options => options.OpenApiVersion = version);
                    services.AddArazzo(options =>
                    {
                        options.WithInfo("Test Workflows", "1.0.0");
                        options.ValidateSourceReferencesOnStartup = validate;
                        options.AddOpenApiSource("orders", "v1");
                        options.AddWorkflow("orders", wf => wf.Step("step", configureStep));
                    });
                    services.AddRouting();
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapMethods("/orders", [httpMethod], () => "ok").WithName("orderOperation");
                        endpoints.MapOpenApi();
                        endpoints.MapArazzo();
                    });
                });
            });

        var host = builder.Build();
        try
        {
            await host.StartAsync();
        }
        catch
        {
            host.Dispose();
            throw;
        }

        return host;
    }
}
