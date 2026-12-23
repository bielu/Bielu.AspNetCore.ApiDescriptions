using System.Text.Json.Nodes;
using Bielu.Arazzo.Models;
using Bielu.Arazzo.SourceResolvers;
using Bielu.AspNetCore.Arazzo;
using Bielu.AspNetCore.Arazzo.Extensions;
using Bielu.AspNetCore.Arazzo.Services;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.Arazzo.Tests.Unit;

public class ArazzoStepBuilderTests
{
    private static ArazzoOptions BuildOptionsWithStep(Action<ArazzoStepBuilder> configureStep)
    {
        var options = new ArazzoOptions();
        options.AddOpenApiSource("api", "v1");
        options.AddAsyncApiSource("events", "v1");
        options.AddWorkflow("wf", wf => wf.Step("step", configureStep));
        return options;
    }

    [Fact]
    public void Operation_ThenChannel_ThrowsAndKeepsOriginalTarget()
    {
        var options = BuildOptionsWithStep(s =>
        {
            s.Operation("createOrder");
            Should.Throw<InvalidOperationException>(() => s.Channel("events", "lightMeasured", ArazzoStepAction.Send));
        });

        var step = options.Workflows[0].Steps[0];
        step.OperationId.ShouldBe("createOrder");
        step.ChannelPath.ShouldBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Channel_WithDynamic_BuildsTheSameStep(bool dynamic)
    {
        // Arrange / Act
        var options = BuildOptionsWithStep(s => s.Channel("events", "orders/placed", ArazzoStepAction.Send, dynamic));

        // Assert
        var step = options.Workflows[0].Steps[0];
        step.ChannelPath.ShouldBe("{$sourceDescriptions.events.url}#/channels/orders~1placed");
        step.Action.ShouldBe(ArazzoStepAction.Send);
    }

    [Fact]
    public void Channel_WithDynamic_ValidatesArguments()
    {
        BuildOptionsWithStep(s =>
        {
            Should.Throw<ArgumentException>(() => s.Channel("events", "", ArazzoStepAction.Send, dynamic: true));
            Should.Throw<ArgumentException>(() => s.Channel("bad.name", "orders", ArazzoStepAction.Send, dynamic: true));
            s.Channel("events", "orders", ArazzoStepAction.Send, dynamic: true);
        });
    }

    [Fact]
    public void Channel_ThenOperationPath_ThrowsAndKeepsOriginalTarget()
    {
        var options = BuildOptionsWithStep(s =>
        {
            s.Channel("events", "lightMeasured", ArazzoStepAction.Send);
            Should.Throw<InvalidOperationException>(() => s.OperationPath("api", "/orders", "post"));
        });

        var step = options.Workflows[0].Steps[0];
        step.ChannelPath.ShouldNotBeNull();
        step.OperationPath.ShouldBeNull();
    }

    [Theory]
    [InlineData("post", "post")]
    [InlineData("POST", "post")]
    [InlineData("QUERY", "query")]
    [InlineData("Query", "query")]
    [InlineData("COPY", "additionalOperations/COPY")]
    [InlineData("copy", "additionalOperations/copy")]
    public void OperationPath_PointsAtTheFieldOrAdditionalOperationsEntryOfTheMethod(string httpMethod, string expectedTail)
    {
        // Arrange
        var options = BuildOptionsWithStep(s => s.OperationPath("api", "/orders", httpMethod));

        // Act
        var operationPath = options.Workflows[0].Steps[0].OperationPath;

        // Assert
        operationPath.ShouldBe($"{{$sourceDescriptions.api.url}}#/paths/~1orders/{expectedTail}");
    }

    [Theory]
    [InlineData("/files/a%20b", "get", "#/paths/~1files~1a%2520b/get")]
    [InlineData("/orders/a%2Fb", "get", "#/paths/~1orders~1a%252Fb/get")]
    [InlineData("/orders", "EX%41", "#/paths/~1orders/additionalOperations/EX%2541")]
    public void OperationPath_PercentInPathOrMethod_ResolvesToTheLiteralKey(string path, string httpMethod, string expectedFragment)
    {
        // Arrange - the pointer sits in a URI fragment, which resolvers percent-decode before reading it.
        var options = BuildOptionsWithStep(s => s.OperationPath("api", path, httpMethod));
        var methodKey = httpMethod == "get" ? "get" : null;
        var pathItem = methodKey is null
            ? new JsonObject { ["additionalOperations"] = new JsonObject { [httpMethod] = new JsonObject() } }
            : new JsonObject { [methodKey] = new JsonObject() };
        var document = new JsonObject
        {
            ["openapi"] = "3.2.0",
            ["paths"] = new JsonObject { [path] = pathItem },
        };

        // Act
        var operationPath = options.Workflows[0].Steps[0].OperationPath!;
        var resolved = new OpenApiJsonSourceResolver()
            .TryResolveOperationPath(document, operationPath[(operationPath.IndexOf('#') + 1)..], out _);

        // Assert
        operationPath.ShouldEndWith(expectedFragment);
        resolved.ShouldBeTrue();
    }

    [Fact]
    public void Workflow_ThenOperation_ThrowsAndKeepsOriginalTarget()
    {
        var options = BuildOptionsWithStep(s =>
        {
            s.Workflow("otherWorkflow");
            Should.Throw<InvalidOperationException>(() => s.Operation("createOrder"));
        });

        var step = options.Workflows[0].Steps[0];
        step.WorkflowId.ShouldBe("otherWorkflow");
        step.OperationId.ShouldBeNull();
    }

    [Fact]
    public void Operation_CalledTwice_Throws()
    {
        var options = BuildOptionsWithStep(s =>
        {
            s.Operation("createOrder");
            Should.Throw<InvalidOperationException>(() => s.Operation("cancelOrder"));
        });

        options.Workflows[0].Steps[0].OperationId.ShouldBe("createOrder");
    }

    [Fact]
    public void Operation_RejectedSecondCallWithInvalidArgument_DoesNotMutateState()
    {
        var options = BuildOptionsWithStep(s =>
        {
            s.Operation("createOrder");
            Should.Throw<ArgumentException>(() => s.OperationPath("", "/orders", "post"));
        });

        var step = options.Workflows[0].Steps[0];
        step.OperationId.ShouldBe("createOrder");
        step.OperationPath.ShouldBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void WithTimeout_RejectsNonPositiveValues(int milliseconds)
    {
        BuildOptionsWithStep(s => Should.Throw<ArgumentOutOfRangeException>(() => s.WithTimeout(milliseconds)));
    }

    [Fact]
    public async Task StepWithNoTarget_FailsAtDocumentValidation_NotAtTheBuilder()
    {
        // The builder only enforces the upper bound (at most one target); the lower bound (at least
        // one target) is the shared ArazzoValidator's job when the document is materialized, so it
        // applies uniformly whether a document was built via this fluent API or some other producer.
        var services = new ServiceCollection();
        services.AddArazzo(options =>
        {
            options.WithInfo("Test", "1.0.0");
            options.AddWorkflow("wf", wf => wf.Step("step", _ => { }));
        });
        var provider = services.BuildServiceProvider();
        var documentProvider = provider.GetRequiredKeyedService<IArazzoDocumentProvider>(ArazzoDefaults.DefaultDocumentName);

        await Should.ThrowAsync<ArazzoDocumentValidationException>(() => documentProvider.GetArazzoDocumentAsync());
    }
}
