using System.Reflection;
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
/// <see cref="AsyncApiOptions.AddMemberFilter"/> leaves the members a predicate rejects out of the document.
/// </summary>
public class MemberFilterTests
{
    private const string DocumentName = "member-filter";

    public sealed record LightMeasured(int Lumens);

    [AsyncApi(DocumentName)]
    public sealed class Channels
    {
        [Channel("light/measured")]
        [SendOperation(typeof(LightMeasured), OperationId = "lightMeasured")]
        public void Measured()
        {
        }

        [Channel("light/dimmed")]
        [SendOperation(typeof(LightMeasured), OperationId = "lightDimmed")]
        public void Dimmed()
        {
        }
    }

    [Fact]
    public void AddMemberFilter_ReturnsTheSameOptions()
    {
        // Arrange
        var options = new AsyncApiOptions();

        // Act
        var result = options.AddMemberFilter((_, _) => true);

        // Assert
        result.ShouldBe(options);
    }

    [Fact]
    public void AddMemberFilter_ThrowsForNullFilter()
    {
        // Arrange
        var options = new AsyncApiOptions();

        // Act & Assert
        Should.Throw<ArgumentNullException>(() => options.AddMemberFilter(null!));
    }

    [Fact]
    public async Task GetAsyncApiDocument_FilterRejectsMember_OmitsItsChannelAndOperations()
    {
        // Act: classes without a document name join every document, so keep only this test's class.
        var document = await GetDocumentAsync(options => options.AddMemberFilter((type, member) =>
            type.Type == typeof(Channels) && member.Member.Name != nameof(Channels.Dimmed)));

        // Assert
        document.Channels.Keys.ShouldBe(["lightmeasured"]);
        document.Operations.Keys.ShouldBe(["lightMeasured"]);
    }

    [Fact]
    public async Task GetAsyncApiDocument_SeveralFilters_KeepsOnlyMembersEveryFilterAccepts()
    {
        // Act
        var document = await GetDocumentAsync(options => options
            .AddMemberFilter((type, _) => type.Type == typeof(Channels))
            .AddMemberFilter((_, member) => member.Member.Name != nameof(Channels.Measured)));

        // Assert
        document.Channels.Keys.ShouldBe(["lightdimmed"]);
        document.Operations.Keys.ShouldBe(["lightDimmed"]);
    }

    [Fact]
    public async Task GetAsyncApiDocument_FilterReceivesTheDeclaringType()
    {
        // Arrange
        var seen = new List<(Type Type, MemberInfo Member)>();

        // Act
        await GetDocumentAsync(options => options.AddMemberFilter((type, member) =>
        {
            seen.Add((type.Type, member.Member));
            return true;
        }));

        // Assert
        seen.Where(entry => entry.Type == typeof(Channels)).Select(entry => entry.Member.Name)
            .ShouldBe([nameof(Channels.Measured), nameof(Channels.Dimmed)], ignoreOrder: true);
        seen.ShouldAllBe(entry => entry.Member == entry.Type || entry.Member.DeclaringType == entry.Type);
    }

    private static async Task<AsyncApiDocument> GetDocumentAsync(Action<AsyncApiOptions> configure)
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAsyncApi(DocumentName, configure);

        await using var app = builder.Build();
        await app.StartAsync();

        var document = await app.Services.GetRequiredKeyedService<IAsyncApiDocumentProvider>(DocumentName)
            .GetAsyncApiDocumentAsync();
        await app.StopAsync();

        return document;
    }
}
