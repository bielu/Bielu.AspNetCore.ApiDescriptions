using Bielu.AspNetCore.AsyncApi.Attributes;
using Bielu.AspNetCore.AsyncApi.Extensions;
using Bielu.AspNetCore.AsyncApi.Services;
using ByteBard.AsyncAPI.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Tests.Integration;

/// <summary>
/// <see cref="AsyncApiTagsAttribute"/> tags members and their operations, and
/// <see cref="AsyncApiOptions.IncludedTags"/> / <see cref="AsyncApiOptions.ExcludedTags"/> filter by those tags
/// and by the operations' own tags.
/// </summary>
public class TagFilterTests
{
    private const string DocumentName = "tag-filter";

    public sealed record InvoiceEvent(string InvoiceId);

    [AsyncApi(DocumentName)]
    [AsyncApiTags("billing")]
    public sealed class BillingChannels
    {
        [Channel("invoices/issued")]
        [SendOperation(typeof(InvoiceEvent), OperationId = "invoiceIssued")]
        public void Issued()
        {
        }

        [Channel("invoices/audited")]
        [AsyncApiTags("internal")]
        [SendOperation(typeof(InvoiceEvent), "audit", OperationId = "invoiceAudited")]
        public void Audited()
        {
        }
    }

    [AsyncApi(DocumentName)]
    public sealed class ShippingChannels
    {
        [Channel("parcels/sent")]
        [SendOperation(typeof(InvoiceEvent), "shipping", OperationId = "parcelSent")]
        public void Sent()
        {
        }
    }

    [Fact]
    public async Task GetAsyncApiDocument_TaggedMembers_AddsClassAndMemberTagsToOperations()
    {
        // Act
        var document = await GetDocumentAsync(options => OnlyThisTestsChannels(options));

        // Assert
        TagsOf(document, "invoiceIssued").ShouldBe(["billing"]);
        TagsOf(document, "invoiceAudited").ShouldBe(["audit", "billing", "internal"]);
        TagsOf(document, "parcelSent").ShouldBe(["shipping"]);
        document.Components.Tags.Keys.ShouldContain("internal");
    }

    [Fact]
    public async Task GetAsyncApiDocument_IncludedTag_KeepsOnlyMembersCarryingIt()
    {
        // Act
        var document = await GetDocumentAsync(options => OnlyThisTestsChannels(options.AddIncludedTag("BILLING")));

        // Assert
        document.Operations.Keys.ShouldBe(["invoiceIssued", "invoiceAudited"], ignoreOrder: true);
    }

    [Fact]
    public async Task GetAsyncApiDocument_IncludedOperationTag_MatchesTheOperationsOwnTags()
    {
        // Act
        var document = await GetDocumentAsync(options => OnlyThisTestsChannels(options.AddIncludedTag("shipping")));

        // Assert
        document.Operations.Keys.ShouldBe(["parcelSent"]);
        document.Channels.Keys.ShouldBe(["parcelssent"]);
    }

    [Fact]
    public async Task GetAsyncApiDocument_ExcludedTag_LeavesMembersCarryingItOut()
    {
        // Act
        var document = await GetDocumentAsync(options => OnlyThisTestsChannels(options.AddExcludedTag("internal")));

        // Assert
        document.Operations.Keys.ShouldBe(["invoiceIssued", "parcelSent"], ignoreOrder: true);
    }

    [Fact]
    public async Task GetAsyncApiDocument_ExcludedTag_WinsOverIncludedTag()
    {
        // Act
        var document = await GetDocumentAsync(options =>
            OnlyThisTestsChannels(options.AddIncludedTag("billing").AddExcludedTag("internal")));

        // Assert
        document.Operations.Keys.ShouldBe(["invoiceIssued"]);
    }

    [Fact]
    public void AddIncludedTag_AddsToCaseInsensitiveSet()
    {
        // Arrange
        var options = new AsyncApiOptions();

        // Act
        var result = options.AddIncludedTag("Billing");

        // Assert
        result.ShouldBe(options);
        options.IncludedTags.Contains("BILLING").ShouldBeTrue();
    }

    [Fact]
    public void AddExcludedTag_AddsToCaseInsensitiveSet()
    {
        // Arrange
        var options = new AsyncApiOptions();

        // Act
        var result = options.AddExcludedTag("Internal");

        // Assert
        result.ShouldBe(options);
        options.ExcludedTags.Contains("internal").ShouldBeTrue();
    }

    [Fact]
    public void AddIncludedTag_ThrowsForNullTag()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() => new AsyncApiOptions().AddIncludedTag(null!));
    }

    [Fact]
    public void AddExcludedTag_ThrowsForNullTag()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() => new AsyncApiOptions().AddExcludedTag(null!));
    }

    [Fact]
    public void AsyncApiTagsAttribute_ThrowsForNullTags()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() => new AsyncApiTagsAttribute(null!));
    }

    // Classes without a document name join every document, so keep only this test's classes.
    private static AsyncApiOptions OnlyThisTestsChannels(AsyncApiOptions options) =>
        options.AddMemberFilter((type, _) => type.Type == typeof(BillingChannels) || type.Type == typeof(ShippingChannels));

    private static IEnumerable<string> TagsOf(AsyncApiDocument document, string operationId) =>
        document.Operations[operationId].Tags.Select(tag => tag.Name);

    private static async Task<AsyncApiDocument> GetDocumentAsync(Action<AsyncApiOptions> configure)
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAsyncApi(DocumentName, options => configure(options));

        await using var app = builder.Build();
        await app.StartAsync();

        var document = await app.Services.GetRequiredKeyedService<IAsyncApiDocumentProvider>(DocumentName)
            .GetAsyncApiDocumentAsync();
        await app.StopAsync();

        return document;
    }
}
