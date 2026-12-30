using Bielu.Arazzo.Models;
using Bielu.AspNetCore.Arazzo.Extensions;
using Bielu.AspNetCore.Arazzo.Services;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.Arazzo.Tests.Unit;

public class ArazzoStepObserveTests
{
    [Fact]
    public async Task Observe_ChannelStep_WritesTheExtensionAndKeepsTheAction()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddArazzo(options =>
        {
            options.ValidateSourceReferencesOnStartup = false;
            options.WithInfo("Test", "1.0.0");
            options.AddSourceDescription("events", "https://example.com/asyncapi.json", ArazzoSourceDescriptionType.AsyncApi);
            options.AddWorkflow("order", workflow => workflow
                .Step("publish", step => step.Channel("events", "order-placed", ArazzoStepAction.Send).Observe()));
        });

        // Act
        var document = await services.BuildServiceProvider()
            .GetRequiredKeyedService<IArazzoDocumentProvider>(ArazzoDefaults.DefaultDocumentName)
            .GetArazzoDocumentAsync();

        // Assert
        var step = document.Workflows[0].Steps[0];
        step.Action.ShouldBe(ArazzoStepAction.Send);
        step.Extensions!["x-observe"]!.GetValue<bool>().ShouldBeTrue();
    }
}
