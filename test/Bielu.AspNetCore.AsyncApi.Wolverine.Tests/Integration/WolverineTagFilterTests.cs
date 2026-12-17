using System.Text.Json.Nodes;
using Bielu.AspNetCore.AsyncApi.Services;
using Bielu.AspNetCore.AsyncApi.Wolverine.Tests.Fixtures;
using Shouldly;
using Wolverine;
using Wolverine.Kafka;
using Wolverine.SignalR;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Wolverine.Tests.Integration;

/// <summary>
/// <c>[AsyncApiTags]</c> on a Wolverine message class: its routes and listeners get the tags, and the document's
/// <c>IncludedTags</c>/<c>ExcludedTags</c> decide whether they are documented.
/// </summary>
public class WolverineTagFilterTests
{
    private const string AcceptedSend = "send.decisions.recommendation-accepted";
    private const string AuditedSend = "send.decisions.recommendation-audited";
    private const string PublishedReceive = "receive.recommendations.recommendations-published";
    private const string OrderPlacedSend = "send.orders.order-placed";
    private const string StockChangedReceive = "receive.stock.stock-changed";

    [Fact]
    public async Task TransformAsync_TaggedMessage_AddsItsTagsToItsOperations()
    {
        // Act
        var document = await GetDocumentAsync(_ => { });

        // Assert
        TagNames(document["operations"]![AcceptedSend]!).ShouldBe(["recommendations"]);
        TagNames(document["operations"]![AuditedSend]!).ShouldBe(["recommendations", "internal"], ignoreOrder: true);
        TagNames(document["operations"]![PublishedReceive]!).ShouldBe(["recommendations"]);
        document["operations"]![OrderPlacedSend]!["tags"].ShouldBeNull();
        document["components"]!["tags"]!["recommendations"].ShouldNotBeNull();
    }

    [Fact]
    public async Task TransformAsync_IncludedTag_DocumentsOnlyRoutesAndListenersOfTaggedMessages()
    {
        // Act
        var document = await GetDocumentAsync(options => options.AddIncludedTag("recommendations"));

        // Assert
        OperationIds(document).ShouldBe([AcceptedSend, AuditedSend, PublishedReceive], ignoreOrder: true);
        var messages = document["components"]!["messages"]!.AsObject();
        messages.ContainsKey("orders.order-placed").ShouldBeFalse();
        messages.ContainsKey("stock.stock-changed").ShouldBeFalse();
        document["channels"]!.AsObject().Select(channel => channel.Value!["address"]!.GetValue<string>())
            .ShouldBe(["decisions", "audit", "recommendations"], ignoreOrder: true);
    }

    [Fact]
    public async Task TransformAsync_IncludedTagInOtherCase_MatchesCaseInsensitively()
    {
        // Act
        var document = await GetDocumentAsync(options => options.AddIncludedTag("Recommendations"));

        // Assert
        OperationIds(document).ShouldContain(AcceptedSend);
        OperationIds(document).ShouldNotContain(OrderPlacedSend);
    }

    [Fact]
    public async Task TransformAsync_ExcludedTag_LeavesTaggedMessagesOutEvenWhenAlsoIncluded()
    {
        // Act
        var document = await GetDocumentAsync(options => options.AddIncludedTag("recommendations").AddExcludedTag("internal"));

        // Assert
        OperationIds(document).ShouldBe([AcceptedSend, PublishedReceive], ignoreOrder: true);
        document["components"]!["messages"]!.AsObject().ContainsKey("decisions.recommendation-audited").ShouldBeFalse();
    }

    [Fact]
    public async Task TransformAsync_OnlyExcludedTag_KeepsUntaggedMessages()
    {
        // Act
        var document = await GetDocumentAsync(options => options.AddExcludedTag("internal"));

        // Assert
        var operationIds = OperationIds(document);
        operationIds.ShouldContain(OrderPlacedSend);
        operationIds.ShouldContain(StockChangedReceive);
        operationIds.ShouldContain(AcceptedSend);
        operationIds.ShouldNotContain(AuditedSend);
    }

    [Fact]
    public async Task TransformAsync_EndpointLeftOutByTags_KeepsTheOtherEndpointsChannelKeys()
    {
        // Arrange: two topics whose channels both resolve to the address "audit". Unfiltered, the first one met
        // (RecommendationAccepted's) takes the key "audit" and RecommendationAudited's is numbered.
        static Task<JsonNode> GetCollidingDocumentAsync(Action<AsyncApiOptions> filter) =>
            WolverineTestApp.GetDocumentAsync("tagged", options =>
            {
                options.AddWolverine(wolverine => wolverine
                    .IncludeSchemes("kafka")
                    .MapChannel(new Uri("kafka://topic/audit-accepted"), "audit")
                    .MapChannel(new Uri("kafka://topic/audit-audited"), "audit"));
                filter(options);
            }, configureWolverine: wolverine =>
            {
                wolverine.PublishMessage<RecommendationAccepted>().ToKafkaTopic("audit-accepted");
                wolverine.PublishMessage<RecommendationAudited>().ToKafkaTopic("audit-audited");
            });

        var unfiltered = await GetCollidingDocumentAsync(_ => { });
        var acceptedChannel = ChannelRef(unfiltered, AcceptedSend);
        var auditedChannel = ChannelRef(unfiltered, AuditedSend);
        acceptedChannel.ShouldNotBe(auditedChannel);

        // Act: leave RecommendationAccepted out
        var filtered = await GetCollidingDocumentAsync(options => options.AddIncludedTag("internal"));

        // Assert: the audited route keeps its key, and a reference to the left-out channel resolves to nothing
        ChannelRef(filtered, AuditedSend).ShouldBe(auditedChannel);
        filtered["channels"]!.AsObject().ContainsKey(acceptedChannel.Split('/')[^1]).ShouldBeFalse();
    }

    [Fact]
    public async Task TransformAsync_SignalRRouteLeftOutByTagsWithoutMappedHub_DocumentsTheOtherRoutes()
    {
        // Arrange: untagged messages are routed to SignalR, whose channel address comes from the mapped hub, and no
        // hub is mapped. The included tag leaves those routes out, so their address is never needed.
        static Task<JsonNode> Act() => WolverineTestApp.GetDocumentAsync("partner", options =>
            {
                options.AddWolverine(wolverine => wolverine.IncludeSchemes("kafka", "signalr"));
                options.AddIncludedTag("recommendations");
            },
            mapHub: false,
            configureWolverine: wolverine => wolverine.PublishMessage<RecommendationAccepted>().ToKafkaTopic("decisions"));

        // Act
        var document = await Act();

        // Assert
        OperationIds(document).ShouldBe([AcceptedSend]);
    }

    [Fact]
    public async Task TransformAsync_DocumentedSignalRRouteWithoutMappedHub_Throws()
    {
        // Arrange: the tagged message goes to SignalR too, so its channel needs the hub's address.
        static Task<JsonNode> Act() => WolverineTestApp.GetDocumentAsync("partner", options =>
            {
                options.AddWolverine(wolverine => wolverine.IncludeSchemes("kafka", "signalr"));
                options.AddIncludedTag("recommendations");
            },
            mapHub: false,
            configureWolverine: wolverine => wolverine.PublishMessage<RecommendationAccepted>().ToSignalR());

        // Act & Assert
        var exception = await Should.ThrowAsync<InvalidOperationException>(Act);
        exception.Message.ShouldContain("found 0 mapped Wolverine hubs");
    }

    // A listener met after the quotes listener resolves to the address its reply channel is keyed by. The reply is
    // added first, right after its listener, so it keeps that key and the later listener's channel is numbered.
    private const string QuoteReplyKey = "receive.quotes.get-quote.reply";

    private static Task<JsonNode> GetReplyCollisionDocumentAsync(Action<AsyncApiOptions> filter) =>
        WolverineTestApp.GetDocumentAsync("replies", options =>
        {
            options.AddWolverine(wolverine => wolverine
                .IncludeSchemes("kafka")
                .IncludeReplies()
                .MapChannel(new Uri("kafka://topic/zzz-audit"), QuoteReplyKey));
            filter(options);
        }, configureWolverine: wolverine =>
        {
            wolverine.ListenToKafkaTopic("quotes").DefaultIncomingMessage<GetQuote>();
            wolverine.ListenToKafkaTopic("zzz-audit").DefaultIncomingMessage<RecommendationsPublished>();
        });

    [Fact]
    public async Task TransformAsync_LaterListenerAtTheReplyKey_KeepsTheReplysKey()
    {
        // Act
        var document = await GetReplyCollisionDocumentAsync(_ => { });

        // Assert
        document["operations"]!["receive.quotes.get-quote"]!["reply"]!["channel"]!["$ref"]!.GetValue<string>()
            .ShouldBe($"#/channels/{QuoteReplyKey}");
        ChannelRef(document, PublishedReceive).ShouldBe($"#/channels/{QuoteReplyKey}.2");
        document["channels"]![$"{QuoteReplyKey}.2"]!["address"]!.GetValue<string>().ShouldBe(QuoteReplyKey);
    }

    [Fact]
    public async Task TransformAsync_ListenerLeftOutByTags_StillReservesItsReplysKey()
    {
        // Act: leave the untagged quotes listener, and so its reply, out
        var document = await GetReplyCollisionDocumentAsync(options => options.AddIncludedTag("recommendations"));

        // Assert: the documented listener keeps its unfiltered key, and the reply's key resolves to nothing
        OperationIds(document).ShouldBe([PublishedReceive]);
        ChannelRef(document, PublishedReceive).ShouldBe($"#/channels/{QuoteReplyKey}.2");
        document["channels"]!.AsObject().ContainsKey(QuoteReplyKey).ShouldBeFalse();
    }

    [Fact]
    public async Task TransformAsync_OperationLeftOutByTags_KeepsTheOtherOperationsIds()
    {
        // Arrange: AuditRouteMessage's second route takes "send.review.route.second", which is PartnerRouteMessage's
        // plain id, so unfiltered PartnerRouteMessage's route is qualified by its channel.
        const string sharedSecond = "send.review.route.second";
        const string partnerThird = "send.review.route.second.third";
        static Task<JsonNode> GetOperationIdDocumentAsync(Action<AsyncApiOptions> filter) =>
            WolverineTestApp.GetDocumentAsync("tagged", options =>
            {
                options.AddWolverine(wolverine => wolverine.IncludeSchemes("kafka"));
                filter(options);
            }, configureWolverine: wolverine =>
            {
                wolverine.PublishMessage<AuditRouteMessage>().ToKafkaTopic("first");
                wolverine.PublishMessage<AuditRouteMessage>().ToKafkaTopic("second");
                wolverine.PublishMessage<PartnerRouteMessage>().ToKafkaTopic("third");
            });

        var unfiltered = await GetOperationIdDocumentAsync(_ => { });
        ChannelRef(unfiltered, sharedSecond).ShouldBe("#/channels/second");
        ChannelRef(unfiltered, partnerThird).ShouldBe("#/channels/third");

        // Act: leave AuditRouteMessage out
        var filtered = await GetOperationIdDocumentAsync(options => options.AddIncludedTag("partner"));

        // Assert: the kept route keeps its id, and the freed id names nothing
        OperationIds(filtered).ShouldBe([partnerThird]);
        ChannelRef(filtered, partnerThird).ShouldBe("#/channels/third");
    }

    [Fact]
    public async Task TransformAsync_SchemaTransformerTakesAReservedId_KeepsItsOperationAndRenumbersTheRoute()
    {
        // Arrange: while AuditRouteMessage's payload schema is generated, a schema transformer adds an operation under
        // the id reserved for that message's first route.
        const string takenId = "send.review.route";
        var document = await WolverineTestApp.GetDocumentAsync("tagged", options =>
        {
            options.AddWolverine(wolverine => wolverine.IncludeSchemes("kafka"));
            options.AddSchemaTransformer((_, context, _) =>
            {
                if (context.JsonTypeInfo.Type == typeof(AuditRouteMessage) && context.Document is { } target)
                {
                    target.Operations.TryAdd(takenId, new ByteBard.AsyncAPI.Models.AsyncApiOperation { Title = "from a schema transformer" });
                }

                return Task.CompletedTask;
            });
        }, configureWolverine: wolverine =>
        {
            wolverine.PublishMessage<AuditRouteMessage>().ToKafkaTopic("first");
            wolverine.PublishMessage<AuditRouteMessage>().ToKafkaTopic("second");
            wolverine.PublishMessage<PartnerRouteMessage>().ToKafkaTopic("third");
        });

        // Assert: the transformer's operation survives, the route moves to a free id, and the later routes keep theirs
        document["operations"]![takenId]!["title"]!.GetValue<string>().ShouldBe("from a schema transformer");
        ChannelRef(document, "send.review.route.first").ShouldBe("#/channels/first");
        ChannelRef(document, "send.review.route.second").ShouldBe("#/channels/second");
        ChannelRef(document, "send.review.route.second.third").ShouldBe("#/channels/third");
    }

    private static string ChannelRef(JsonNode document, string operationId) =>
        document["operations"]![operationId]!["channel"]!["$ref"]!.GetValue<string>();

    private static Task<JsonNode> GetDocumentAsync(Action<AsyncApiOptions> filter) =>
        WolverineTestApp.GetDocumentAsync("tagged", options =>
        {
            options.AddWolverine(wolverine => wolverine.IncludeSchemes("kafka"));
            filter(options);
        }, configureWolverine: wolverine =>
        {
            wolverine.PublishMessage<RecommendationAccepted>().ToKafkaTopic("decisions");
            wolverine.PublishMessage<RecommendationAudited>().ToKafkaTopic("audit");
            wolverine.ListenToKafkaTopic("recommendations").DefaultIncomingMessage<RecommendationsPublished>();
        });

    private static List<string> OperationIds(JsonNode document) =>
        document["operations"]!.AsObject().Select(operation => operation.Key).ToList();

    private static List<string> TagNames(JsonNode operation) =>
        operation["tags"]!.AsArray().Select(tag => tag!["name"]!.GetValue<string>()).ToList();
}
