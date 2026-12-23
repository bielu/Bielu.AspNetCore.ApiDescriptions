using Bielu.AspNetCore.Arazzo.SourceResolvers;
using Microsoft.OpenApi;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.Arazzo.Tests.Unit;

public class OpenApiSourceResolverTests
{
    private static OpenApiDocument CreateDocument()
    {
        var document = new OpenApiDocument
        {
            Info = new OpenApiInfo { Title = "Orders", Version = "1.0.0" },
            Paths = new OpenApiPaths
            {
                ["/orders"] = new OpenApiPathItem
                {
                    Operations = new()
                    {
                        [HttpMethod.Post] = new OpenApiOperation { OperationId = "createOrder" },
#if NET11_0_OR_GREATER
                        [HttpMethod.Query] = new OpenApiOperation { OperationId = "searchOrders" },
                        [new HttpMethod("COPY")] = new OpenApiOperation { OperationId = "copyOrder" },
#endif
                    },
                },
            },
            Webhooks = new Dictionary<string, IOpenApiPathItem>
            {
                ["orderShipped"] = new OpenApiPathItem
                {
                    Operations = new() { [HttpMethod.Post] = new OpenApiOperation { OperationId = "orderShipped" } },
                },
            },
        };
        return document;
    }

    [Theory]
    [InlineData("createOrder")]
    [InlineData("orderShipped")]
    public void TryResolveOperation_FindsPathAndWebhookOperations(string operationId)
    {
        // Arrange
        var resolver = new OpenApiSourceResolver();

        // Act
        var resolved = resolver.TryResolveOperation(CreateDocument(), operationId, out var operation);

        // Assert
        resolved.ShouldBeTrue();
        operation!["operationId"]!.GetValue<string>().ShouldBe(operationId);
    }

    [Fact]
    public void TryResolveOperation_UnknownOperationId_ReturnsFalse()
    {
        // Arrange
        var resolver = new OpenApiSourceResolver();

        // Act
        var resolved = resolver.TryResolveOperation(CreateDocument(), "doesNotExist", out var operation);

        // Assert
        resolved.ShouldBeFalse();
        operation.ShouldBeNull();
    }

    [Theory]
    [InlineData("/paths/~1orders/post", true)]
    [InlineData("/webhooks/orderShipped/post", true)]
    [InlineData("/paths/~1orders/delete", false)]
    [InlineData("/paths/~1missing/post", false)]
    [InlineData("/info", false)]
    public void TryResolveOperationPath_ResolvesOperationObjectsOnly(string pointer, bool expected)
    {
        // Arrange
        var resolver = new OpenApiSourceResolver();

        // Act
        var resolved = resolver.TryResolveOperationPath(CreateDocument(), pointer, out var operation);

        // Assert
        resolved.ShouldBe(expected);
        (operation is not null).ShouldBe(expected);
    }

    [Fact]
    public void TryResolveOperation_ReturnsACopy_SoChangingItLeavesLaterLookupsAlone()
    {
        // Arrange
        var resolver = new OpenApiSourceResolver();
        var document = CreateDocument();
        resolver.TryResolveOperation(document, "createOrder", out var first);

        // Act
        first!["operationId"] = "changed";
        var resolvedAgain = resolver.TryResolveOperation(document, "createOrder", out _);

        // Assert
        resolvedAgain.ShouldBeTrue();
    }

    [Fact]
    public void TryResolveOperation_ReturnsAnOperationDetachedFromTheDocument()
    {
        // Arrange - a node still in its parsed document would keep the whole document alive with it.
        var resolver = new OpenApiSourceResolver();

        // Act
        resolver.TryResolveOperation(CreateDocument(), "createOrder", out var operation);

        // Assert
        operation!.Parent.ShouldBeNull();
    }

    [Fact]
    public void RecordServedDocument_ResolvesEveryLookupAgainstTheSnapshot()
    {
        // Arrange - a self-wired document is serialized once per validation pass, as it is served.
        var resolver = new OpenApiSourceResolver();
        var document = CreateDocument();
        OpenApiSourceResolver.RecordServedDocument(document, OpenApiSpecVersion.OpenApi3_1);
        document.Paths.Remove("/orders");

        // Act
        var resolved = resolver.TryResolveOperationPath(document, "/paths/~1orders/post", out _);

        // Assert
        resolved.ShouldBeTrue();
    }

    [Fact]
    public void TryResolveOperation_WithoutSnapshot_ResolvesTheDocumentAsItIsNow()
    {
        // Arrange
        var resolver = new OpenApiSourceResolver();
        var document = CreateDocument();
        resolver.TryResolveOperation(document, "createOrder", out _).ShouldBeTrue();
        document.Paths.Remove("/orders");

        // Act
        var resolved = resolver.TryResolveOperation(document, "createOrder", out _);

        // Assert
        resolved.ShouldBeFalse();
    }

    [Fact]
    public void TryResolveOperation_ThrowsForNullArguments()
    {
        // Arrange
        var resolver = new OpenApiSourceResolver();

        // Act + Assert
        Should.Throw<ArgumentNullException>(() => resolver.TryResolveOperation(null!, "createOrder", out _));
        Should.Throw<ArgumentNullException>(() => resolver.TryResolveOperation(CreateDocument(), null!, out _));
        Should.Throw<ArgumentNullException>(() => resolver.TryResolveOperationPath(null!, "/paths", out _));
        Should.Throw<ArgumentNullException>(() => resolver.TryResolveOperationPath(CreateDocument(), null!, out _));
    }

#if NET11_0_OR_GREATER
    [Theory]
    [InlineData("searchOrders")]
    [InlineData("copyOrder")]
    public void TryResolveOperation_FindsQueryAndAdditionalOperations(string operationId)
    {
        // Arrange
        var resolver = new OpenApiSourceResolver();

        // Act
        var resolved = resolver.TryResolveOperation(CreateDocument(), operationId, out var operation);

        // Assert
        resolved.ShouldBeTrue();
        operation!["operationId"]!.GetValue<string>().ShouldBe(operationId);
    }

    [Theory]
    [InlineData("/paths/~1orders/query", true)]
    [InlineData("/paths/~1orders/additionalOperations/COPY", true)]
    // OpenAPI 3.2 keeps COPY under additionalOperations, where a pointer to a "copy" field finds nothing.
    [InlineData("/paths/~1orders/copy", false)]
    [InlineData("/paths/~1orders/additionalOperations/copy", false)]
    public void TryResolveOperationPath_FollowsTheOpenApi32Layout(string pointer, bool expected)
    {
        // Arrange
        var resolver = new OpenApiSourceResolver();

        // Act
        var resolved = resolver.TryResolveOperationPath(CreateDocument(), pointer, out _);

        // Assert
        resolved.ShouldBe(expected);
    }
#endif
}
