using Bielu.AspNetCore.OpenRpc.Attributes;
using Bielu.AspNetCore.OpenRpc.Extensions;
using Bielu.AspNetCore.OpenRpc.Transformers;
using Bielu.OpenRpc.Models;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.OpenRpc.Tests.Unit;

public class OpenRpcOptionsTests
{
    [Fact]
    public void FluentMethods_ReturnTheSameOptions()
    {
        // Arrange
        var options = new OpenRpcOptions();

        // Act
        var result = options
            .WithInfo("Calc", "2.0.0", "A calculator.")
            .AddServer("ws://localhost/rpc", "local")
            .AddMethod(new OpenRpcMethod { Name = "ping", Params = [] })
            .AddDocumentTransformer((_, _, _) => Task.CompletedTask)
            .AddSerializedDocumentTransformer((document, _, _) => ValueTask.FromResult(document));

        // Assert
        result.ShouldBeSameAs(options);
        options.Info!.Description.ShouldBe("A calculator.");
        options.Servers.Single().Name.ShouldBe("local");
    }

    [Fact]
    public void WithInfo_ThrowsForMissingTitleOrVersion()
    {
        var options = new OpenRpcOptions();
        Should.Throw<ArgumentException>(() => options.WithInfo("", "1.0.0"));
        Should.Throw<ArgumentException>(() => options.WithInfo("T", " "));
    }

    [Fact]
    public void AddMethods_ThrowForNullArguments()
    {
        var options = new OpenRpcOptions();
        Should.Throw<ArgumentException>(() => options.AddServer((string)null!));
        Should.Throw<ArgumentNullException>(() => options.AddServer((OpenRpcServer)null!));
        Should.Throw<ArgumentNullException>(() => options.AddMethod(null!));
        Should.Throw<ArgumentNullException>(() => options.AddMethodProvider(null!));
        Should.Throw<ArgumentNullException>(() => options.AddDocumentTransformer((IOpenRpcDocumentTransformer)null!));
        Should.Throw<ArgumentNullException>(() => options.AddDocumentTransformer((Func<OpenRpcDocument, OpenRpcDocumentTransformerContext, CancellationToken, Task>)null!));
        Should.Throw<ArgumentNullException>(() => options.AddSerializedDocumentTransformer((IOpenRpcSerializedDocumentTransformer)null!));
        Should.Throw<ArgumentNullException>(() => options.AddSerializedDocumentTransformer((Func<string, OpenRpcSerializedDocumentContext, CancellationToken, ValueTask<string>>)null!));
    }

    [Fact]
    public void AddOpenRpc_ThrowsForInvalidArguments()
    {
        var services = new ServiceCollection();
        Should.Throw<ArgumentNullException>(() => ((IServiceCollection)null!).AddOpenRpc());
        Should.Throw<ArgumentException>(() => services.AddOpenRpc(" "));
        Should.Throw<ArgumentNullException>(() => services.AddOpenRpc("v1", null!));
    }

    [Fact]
    public void Attributes_ThrowForMissingNameOrMessage()
    {
        Should.Throw<ArgumentException>(() => new OpenRpcMethodAttribute(""));
        Should.Throw<ArgumentException>(() => new OpenRpcErrorAttribute(1, " "));
        new OpenRpcMethodAttribute().Name.ShouldBeNull();
    }
}
