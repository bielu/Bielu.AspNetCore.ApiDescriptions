using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Bielu.Arazzo.Models;
using Bielu.AspNetCore.Arazzo.Extensions;
using Bielu.AspNetCore.Arazzo.Services;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.Arazzo.Tests.Unit;

public class ArazzoStepQuestionTests
{
    [JsonConverter(typeof(JsonStringEnumConverter<Decision>))]
    internal enum Decision
    {
        [JsonStringEnumMemberName("approve")]
        Approve,

        [JsonStringEnumMemberName("reject")]
        Reject,
    }

    internal sealed record Inputs(Decision Decision, bool Urgent, string? Reason = null);

    private sealed class ApproveStep;

    private static async Task<ArazzoStep> BuildStepAsync(Action<ArazzoStepBuilder> configure, Action<ArazzoWorkflowBuilder>? inputs = null)
    {
        var services = new ServiceCollection();
        services.AddArazzo(options =>
        {
            options.ValidateSourceReferencesOnStartup = false;
            options.WithInfo("Test", "1.0.0");
            options.AddSourceDescription("api", "https://example.com/openapi.json", ArazzoSourceDescriptionType.OpenApi);
            options.AddComponentInputs("shared", JsonNode.Parse("""{"type":"object","properties":{"decision":{"type":"string"}}}""")!);
            options.AddWorkflow("review", workflow =>
            {
                workflow.Step("details", step =>
                {
                    step.Operation("getDetails");
                    configure(step);
                });
                workflow.Step("next", step => step.Operation("next"));
                workflow.Step<ApproveStep>(step => step.Operation("approve"));

                // After the steps on purpose: the order must not matter.
                (inputs ?? (w => w.WithInputs<Inputs>(new JsonSerializerOptions(JsonSerializerDefaults.Web))))(workflow);
            });
        });
        var document = await services.BuildServiceProvider()
            .GetRequiredKeyedService<IArazzoDocumentProvider>(ArazzoDefaults.DefaultDocumentName)
            .GetArazzoDocumentAsync();
        return document.Workflows[0].Steps[0];
    }

    private static string? Condition(ArazzoStep step) => step.OnSuccess![0].Value!.Criteria![0].Condition;

    [Fact]
    public async Task Ask_WithInputs_WritesTheExtension()
    {
        // Act
        var step = await BuildStepAsync(s => s.Ask("Pay {$steps.details.outputs.amount}?", "decision", "reason"));

        // Assert
        JsonNode.DeepEquals(
            step.Extensions!["x-ask"],
            JsonNode.Parse("""{"message":"Pay {$steps.details.outputs.amount}?","inputs":["decision","reason"]}""")).ShouldBeTrue();
    }

    [Fact]
    public async Task OnAnswer_WithText_GoesToTheStepOnThatAnswer()
    {
        // Act
        var step = await BuildStepAsync(s => s.Ask("Pay?", "decision").OnAnswer("decision", "approve", "next"));

        // Assert
        var action = step.OnSuccess.ShouldHaveSingleItem().Value!;
        action.Name.ShouldBe("decision-approve");
        action.Type.ShouldBe(ArazzoSuccessActionType.Goto);
        action.StepId.ShouldBe("next");
        Condition(step).ShouldBe("$inputs.decision == 'approve'");
    }

    [Fact]
    public async Task OnAnswer_WithBoolean_ComparesWithoutQuotes()
    {
        // Act
        var step = await BuildStepAsync(s => s.Ask("Urgent?", "urgent").OnAnswer("urgent", true, "next"));

        // Assert
        Condition(step).ShouldBe("$inputs.urgent == true");
    }

    [Fact]
    public async Task OnAnswer_WithQuoteInText_DoublesIt()
    {
        // Act
        var step = await BuildStepAsync(s => s.Ask("Why?", "reason").OnAnswer("reason", "it's broken", "next"));

        // Assert
        Condition(step).ShouldBe("$inputs.reason == 'it''s broken'");
    }

    [Fact]
    public async Task OnAnswer_WithMarkerType_UsesItsStepId()
    {
        // Act
        var step = await BuildStepAsync(s => s.Ask("Pay?", "decision").OnAnswer<ApproveStep>("decision", "approve"));

        // Assert
        step.OnSuccess![0].Value!.StepId.ShouldBe(ArazzoId.FromType<ApproveStep>());
    }

    [Fact]
    public async Task Ask_ForUnknownInput_ThrowsNamingTheOnesThereAre()
    {
        // Act
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => BuildStepAsync(s => s.Ask("Pay?", "Decision")));

        // Assert
        exception.Message.ShouldContain("asks for 'Decision'");
        exception.Message.ShouldContain("'decision', 'urgent', 'reason'");
    }

    [Fact]
    public async Task Ask_InWorkflowWithoutInputs_Throws()
        => (await Should.ThrowAsync<InvalidOperationException>(() => BuildStepAsync(s => s.Ask("Pay?", "decision"), _ => { })))
            .Message.ShouldContain("it has none");

    [Fact]
    public async Task Ask_WithInputsReference_IsNotChecked()
    {
        // Act
        var step = await BuildStepAsync(s => s.Ask("Pay?", "decision"), w => w.WithInputsReference("shared"));

        // Assert
        step.Extensions!.ShouldContainKey("x-ask");
    }

    [Fact]
    public async Task OnAnswer_ForAnswerNotInTheEnum_Throws()
        => (await Should.ThrowAsync<InvalidOperationException>(() => BuildStepAsync(s => s.Ask("Pay?", "decision").OnAnswer("decision", "approved", "next"))))
            .Message.ShouldContain("can only be \"approve\", \"reject\"");

    [Fact]
    public async Task OnAnswer_ForInputNotAskedFor_Throws()
        => (await Should.ThrowAsync<InvalidOperationException>(() => BuildStepAsync(s => s.Ask("Why?", "reason").OnAnswer("decision", "approve", "next"))))
            .Message.ShouldContain("'decision', which it doesn't ask for");

    [Fact]
    public async Task Ask_WithInvalidArguments_Throws()
    {
        await Should.ThrowAsync<ArgumentException>(() => BuildStepAsync(s => s.Ask(" ", "decision")));
        await Should.ThrowAsync<ArgumentException>(() => BuildStepAsync(s => s.Ask("Pay?")));
        await Should.ThrowAsync<ArgumentException>(() => BuildStepAsync(s => s.Ask("Pay?", "decision", "")));
    }

    [Theory]
    [InlineData("decision label")]
    [InlineData("a=b")]
    [InlineData("it's")]
    [InlineData("a#b")]
    [InlineData("a[0]")]
    public async Task OnAnswer_ForNameAConditionCannotRead_Throws(string input)
        => (await Should.ThrowAsync<ArgumentException>(() => BuildStepAsync(
                s => s.Ask("Pay?", input).OnAnswer(input, "approve", "next"),
                w => w.WithInputs(InputsNamed(input)))))
            .Message.ShouldContain($"can't read the input '{input}'");

    [Theory]
    [InlineData("decision-label")]
    [InlineData("order.decision")]
    [InlineData("decision.")]
    [InlineData("decyzja_ż")]
    public async Task OnAnswer_ForNameAConditionCanRead_WritesIt(string input)
    {
        // Act
        var step = await BuildStepAsync(s => s.Ask("Pay?", input).OnAnswer(input, "approve", "next"), w => w.WithInputs(InputsNamed(input)));

        // Assert
        Condition(step).ShouldBe($"$inputs.{input} == 'approve'");
    }

    [Fact]
    public async Task Ask_ForNameAConditionCannotRead_IsAllowed()
    {
        // Act
        var step = await BuildStepAsync(s => s.Ask("Pay?", "decision label"), w => w.WithInputs(InputsNamed("decision label")));

        // Assert
        step.Extensions!.ShouldContainKey("x-ask");
    }

    private static JsonTypeInfo InputsNamed(string name) => new JsonSerializerOptions
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { type => type.Properties.Where(property => property.Name == "Value").ToList().ForEach(property => property.Name = name) },
        },
    }.GetTypeInfo(typeof(Named));

    private sealed record Named(string Value);

    [Fact]
    public async Task OnAnswer_WithInvalidArguments_Throws()
    {
        await Should.ThrowAsync<ArgumentException>(() => BuildStepAsync(s => s.Ask("Pay?", "decision").OnAnswer("", "approve", "next")));
        await Should.ThrowAsync<ArgumentNullException>(() => BuildStepAsync(s => s.Ask("Pay?", "decision").OnAnswer("decision", null!, "next")));
        await Should.ThrowAsync<ArgumentException>(() => BuildStepAsync(s => s.Ask("Pay?", "decision").OnAnswer("decision", "approve", "not an id")));
    }
}
