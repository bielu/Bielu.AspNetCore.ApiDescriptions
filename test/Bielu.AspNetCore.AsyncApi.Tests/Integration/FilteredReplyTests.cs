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
/// When filtering leaves out the member that declares a reply's channel or messages, the reply no longer points at them.
/// </summary>
public class FilteredReplyTests
{
    private const string DocumentName = "filtered-reply";

    public sealed record PlaceOrder(string OrderId);

    public sealed record OrderQueued(string OrderId);

    public sealed record OrderAccepted(string OrderId);

    public sealed record OrderRejected(string OrderId);

    [AsyncApi(DocumentName)]
    public sealed class Requests
    {
        [Channel("orders/place")]
        [SendOperation(typeof(PlaceOrder), OperationId = "placeOrder", ReplyChannel = "orders/queued",
            ReplyMessageIds = ["orderQueued"])]
        public void Place()
        {
        }

        [Channel("orders/check")]
        [SendOperation(typeof(PlaceOrder), OperationId = "checkOrder", ReplyChannel = "orders/status",
            ReplyMessageIds = ["orderAccepted", "orderRejected"])]
        public void Check()
        {
        }

        [Channel("orders/reject")]
        [SendOperation(typeof(PlaceOrder), OperationId = "rejectOrder", ReplyChannel = "orders/status",
            ReplyMessageIds = ["orderRejected"], ReplyAddressLocation = "$message.header#/replyTo")]
        public void Reject()
        {
        }
    }

    [AsyncApi(DocumentName)]
    public sealed class Replies
    {
        [Channel("orders/queued")]
        [AsyncApiTags("internal")]
        [Message(typeof(OrderQueued), MessageId = "orderQueued")]
        [ReceiveOperation(OperationId = "orderQueuedReceived")]
        public void Queued()
        {
        }

        [Channel("orders/status")]
        [Message(typeof(OrderAccepted), MessageId = "orderAccepted")]
        [ReceiveOperation(OperationId = "orderAcceptedReceived")]
        public void Accepted()
        {
        }

        [Channel("orders/status")]
        [AsyncApiTags("internal")]
        [Message(typeof(OrderRejected), MessageId = "orderRejected")]
        [ReceiveOperation(OperationId = "orderRejectedReceived")]
        public void Rejected()
        {
        }
    }

    [Fact]
    public async Task GetAsyncApiDocument_ReplyChannelFilteredOut_RemovesTheReply()
    {
        // Act
        var document = await GetDocumentAsync(options => OnlyThisTestsChannels(options).AddExcludedTag("internal"));

        // Assert
        document.Channels.ContainsKey("ordersqueued").ShouldBeFalse();
        document.Operations["placeOrder"].Reply.ShouldBeNull();
    }

    [Fact]
    public async Task GetAsyncApiDocument_ReplyMessageFilteredOutOfKeptChannel_RemovesOnlyThatMessage()
    {
        // Act
        var document = await GetDocumentAsync(options => OnlyThisTestsChannels(options).AddExcludedTag("internal"));

        // Assert
        document.Channels["ordersstatus"].Messages.Keys.ShouldBe(["orderAccepted"]);
        var reply = document.Operations["checkOrder"].Reply.ShouldNotBeNull();
        reply.Channel.ShouldNotBeNull().Reference.Reference.ShouldBe("#/channels/ordersstatus");
        reply.Messages.Select(message => message.Reference.Reference)
            .ShouldBe(["#/channels/ordersstatus/messages/orderAccepted"]);
    }

    [Fact]
    public async Task GetAsyncApiDocument_EveryReplyMessageFilteredOut_KeepsOnlyTheReplyAddress()
    {
        // Act
        var document = await GetDocumentAsync(options => OnlyThisTestsChannels(options).AddExcludedTag("internal"));

        // Assert
        var reply = document.Operations["rejectOrder"].Reply.ShouldNotBeNull();
        reply.Address.ShouldNotBeNull().Location.ShouldBe("$message.header#/replyTo");
        reply.Channel.ShouldBeNull();
        reply.Messages.ShouldBeNull();
    }

    [Fact]
    public async Task GetAsyncApiDocument_NothingFilteredOut_KeepsTheReplies()
    {
        // Act
        var document = await GetDocumentAsync(options => OnlyThisTestsChannels(options));

        // Assert
        document.Operations["placeOrder"].Reply.ShouldNotBeNull().Messages
            .Select(message => message.Reference.Reference)
            .ShouldBe(["#/channels/ordersqueued/messages/orderQueued"]);
        document.Operations["checkOrder"].Reply.ShouldNotBeNull().Messages.Count.ShouldBe(2);
    }

    // Classes without a document name join every document, so keep only this test's classes.
    private static AsyncApiOptions OnlyThisTestsChannels(AsyncApiOptions options) =>
        options.AddMemberFilter((type, _) => type.Type == typeof(Requests) || type.Type == typeof(Replies));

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
