using Bielu.AspNetCore.AsyncApi.Attributes;
using Bielu.AspNetCore.AsyncApi.Extensions;
using Bielu.AspNetCore.AsyncApi.Services;
using ByteBard.AsyncAPI.Bindings.Kafka;
using ByteBard.AsyncAPI.Models;
using ByteBard.AsyncAPI.Models.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Tests.Integration;

/// <summary>
/// <see cref="AsyncApiOptions.IncludedProtocols"/> keeps only the servers of the listed protocols and the channels
/// on them, including channels a document transformer adds.
/// </summary>
public class ProtocolFilterTests
{
    private const string DocumentName = "protocol-filter";

    public sealed record OrderEvent(string OrderId);

    [AsyncApi(DocumentName)]
    public sealed class Channels
    {
        [Channel("orders/created", Servers = ["broker"])]
        [SendOperation(typeof(OrderEvent), OperationId = "orderCreated",
            ReplyChannel = "orders/queued", ReplyMessageIds = ["orderQueuedEvent"])]
        public void Created()
        {
        }

        [Channel("orders/confirmed", Servers = ["broker"])]
        [SendOperation(typeof(OrderEvent), OperationId = "orderConfirmed",
            ReplyChannel = "orders/queued", ReplyMessageIds = ["orderQueuedEvent"],
            ReplyAddressLocation = "$message.header#/replyTo")]
        public void Confirmed()
        {
        }

        [Channel("orders/queued", Servers = ["queues"])]
        [Message(typeof(OrderEvent), MessageId = "orderQueuedEvent")]
        [SendOperation(typeof(OrderEvent), OperationId = "orderQueued")]
        public void Queued()
        {
        }

        [Channel("orders/mirrored", Servers = ["broker", "queues"])]
        [SendOperation(typeof(OrderEvent), OperationId = "orderMirrored")]
        public void Mirrored()
        {
        }

        [Channel("stock/changed")]
        [SendOperation(typeof(OrderEvent), OperationId = "stockChanged")]
        public void StockChanged()
        {
        }

        [Channel("audit")]
        [SendOperation(typeof(OrderEvent), OperationId = "audited")]
        public void Audited()
        {
        }
    }

    [Fact]
    public async Task GetAsyncApiDocument_NoIncludedProtocols_KeepsEverything()
    {
        // Act
        var document = await GetDocumentAsync(_ => { });

        // Assert
        document.Servers.Keys.ShouldBe(["broker", "queues"], ignoreOrder: true);
        document.Channels.Keys.ShouldBe(
            ["orderscreated", "ordersconfirmed", "ordersqueued", "ordersmirrored", "stockchanged", "audit", "late"],
            ignoreOrder: true);
        document.Operations["orderCreated"].Reply.ShouldNotBeNull().Messages.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task GetAsyncApiDocument_IncludedProtocol_KeepsItsServersAndChannels()
    {
        // Act
        var document = await GetDocumentAsync(options => options.AddIncludedProtocol("KAFKA"));

        // Assert
        document.Servers.Keys.ShouldBe(["broker"]);
        document.Channels.Keys.ShouldBe(["orderscreated", "ordersconfirmed", "ordersmirrored", "stockchanged"], ignoreOrder: true);
        document.Operations.Keys.ShouldBe(["orderCreated", "orderConfirmed", "orderMirrored", "stockChanged"], ignoreOrder: true);
    }

    [Fact]
    public async Task GetAsyncApiDocument_IncludedProtocol_LeavesNoReferenceToRemovedServersOrChannels()
    {
        // Act
        var document = await GetDocumentAsync(options => options.AddIncludedProtocol("kafka"));
        var json = AsyncApiSerializationHelper.SerializeV3ToJson(document);

        // Assert
        json.ShouldNotContain("#/servers/queues");
        json.ShouldNotContain("#/channels/ordersqueued");
        json.ShouldNotContain("#/channels/late");
    }

    [Fact]
    public async Task GetAsyncApiDocument_IncludedProtocol_RemovesReferencesToRemovedServers()
    {
        // Act
        var document = await GetDocumentAsync(options => options.AddIncludedProtocol("kafka"));

        // Assert
        document.Channels["ordersmirrored"].Servers.Select(server => server.Reference.Reference)
            .ShouldBe(["#/servers/broker"]);
    }

    [Fact]
    public async Task GetAsyncApiDocument_IncludedProtocol_RemovesReplyOnRemovedChannel()
    {
        // Act
        var document = await GetDocumentAsync(options => options.AddIncludedProtocol("kafka"));

        // Assert
        document.Operations["orderCreated"].Reply.ShouldBeNull();
    }

    [Fact]
    public async Task GetAsyncApiDocument_IncludedProtocol_KeepsOnlyTheAddressOfReplyOnRemovedChannel()
    {
        // Act
        var document = await GetDocumentAsync(options => options.AddIncludedProtocol("kafka"));

        // Assert
        var reply = document.Operations["orderConfirmed"].Reply.ShouldNotBeNull();
        reply.Address.ShouldNotBeNull().Location.ShouldBe("$message.header#/replyTo");
        reply.Channel.ShouldBeNull();
        reply.Messages.ShouldBeNull();
    }

    [Fact]
    public async Task GetAsyncApiDocument_OtherProtocol_RemovesChannelsWithoutServersOrBindings()
    {
        // Act
        var document = await GetDocumentAsync(options => options.AddIncludedProtocol("sqs"));

        // Assert: "late" comes from a document transformer, so the filter runs after transformers.
        document.Servers.Keys.ShouldBe(["queues"]);
        document.Channels.Keys.ShouldBe(["ordersqueued", "ordersmirrored", "late"], ignoreOrder: true);
        document.Operations.Keys.ShouldBe(["orderQueued", "orderMirrored", "lateOperation"], ignoreOrder: true);
        document.Operations["orderQueued"].Reply.ShouldBeNull();
    }

    [Fact]
    public async Task GetAsyncApiDocument_UnknownProtocol_RemovesEveryServerAndChannel()
    {
        // Act
        var document = await GetDocumentAsync(options => options.AddIncludedProtocol("mqtt"));

        // Assert
        document.Servers.ShouldBeEmpty();
        document.Channels.ShouldBeEmpty();
        document.Operations.ShouldBeEmpty();
    }

    [Fact]
    public void AddIncludedProtocol_AddsToCaseInsensitiveSet()
    {
        // Arrange
        var options = new AsyncApiOptions();

        // Act
        var result = options.AddIncludedProtocol("Kafka");

        // Assert
        result.ShouldBe(options);
        options.IncludedProtocols.Contains("kafka").ShouldBeTrue();
    }

    [Fact]
    public void AddIncludedProtocol_ThrowsForNullProtocol()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() => new AsyncApiOptions().AddIncludedProtocol(null!));
    }

    [Fact]
    public void Apply_PrefixedBindingKey_MatchesTheProtocol()
    {
        // Arrange: custom protocols register their bindings under an "x-" key, like the gRPC one.
        var channel = new AsyncApiChannel { Address = "greeter" };
        channel.Bindings = new AsyncApiBindings<IChannelBinding> { ["x-grpc"] = new KafkaChannelBinding() };
        var document = new AsyncApiDocument
        {
            Channels = new Dictionary<string, AsyncApiChannel> { ["greeter"] = channel },
        };

        // Act
        AsyncApiProtocolFilter.Apply(document, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "grpc" });

        // Assert
        document.Channels.Keys.ShouldBe(["greeter"]);
    }

    [Fact]
    public void Apply_ReferencesSpelledDifferently_MatchTheKeysTheyDecodeTo()
    {
        // Arrange: percent-encoding and the JSON Pointer escapes ~0 and ~1 spell the same keys differently.
        var document = new AsyncApiDocument
        {
            Servers = new Dictionary<string, AsyncApiServer>
            {
                ["broker"] = new() { Host = "localhost:9092", Protocol = "kafka" },
                ["queues"] = new() { Host = "sqs.eu-west-1.amazonaws.com", Protocol = "sqs" },
            },
            Channels = new Dictionary<string, AsyncApiChannel>
            {
                ["kept"] = ChannelOn("#/servers/%62roker", "#/servers/qu%65ues"),
                ["queue"] = ChannelOn("#/servers/%71ueues"),
                ["a/b"] = ChannelOn("#/servers/queues"),
                ["a~b"] = ChannelOn("#/servers/queues"),
            },
            Operations = new Dictionary<string, AsyncApiOperation>
            {
                ["encoded"] = OperationOn("#/channels/%71ueue"),
                ["slash"] = OperationOn("#/channels/a~1b"),
                ["tilde"] = OperationOn("#/channels/a~0b"),
                ["kept"] = OperationOn("#/channels/kept"),
            },
        };
        document.Operations["kept"].Reply = new AsyncApiOperationReply
        {
            Channel = new AsyncApiChannelReference("#/channels/%71ueue"),
            Messages = [new AsyncApiMessageReference("#/channels/%71ueue/messages/queued")],
        };

        // Act
        AsyncApiProtocolFilter.Apply(document, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "kafka" });
        AsyncApiReplyReconciler.Apply(document);

        // Assert
        document.Channels.Keys.ShouldBe(["kept"]);
        document.Channels["kept"].Servers.Select(server => server.Reference.Reference).ShouldBe(["#/servers/%62roker"]);
        document.Operations.Keys.ShouldBe(["kept"]);
        document.Operations["kept"].Reply.ShouldBeNull();
    }

    [Fact]
    public void Apply_ChannelsAndServersReferencingComponents_AreJudgedByTheirTargets()
    {
        // Arrange: a transformer may keep channels and servers in components and point at them with $ref.
        var shared = new AsyncApiChannel
        {
            Bindings = new AsyncApiBindings<IChannelBinding> { new KafkaChannelBinding { Topic = "orders" } },
        };
        var onRemote = ChannelOn("#/servers/remote", "#/servers/queues");
        var document = new AsyncApiDocument
        {
            Servers = new Dictionary<string, AsyncApiServer>
            {
                ["remote"] = new AsyncApiServerReference("#/components/servers/kafkaBroker"),
                ["queues"] = new() { Host = "sqs.eu-west-1.amazonaws.com", Protocol = "sqs" },
            },
            Channels = new Dictionary<string, AsyncApiChannel>
            {
                ["orders"] = new AsyncApiChannelReference("#/components/channels/shared"),
                ["remote"] = new AsyncApiChannelReference("#/components/channels/onRemote"),
                ["dangling"] = new AsyncApiChannelReference("#/components/channels/missing"),
            },
            Components = new AsyncApiComponents
            {
                Servers = new Dictionary<string, AsyncApiServer>
                {
                    ["kafkaBroker"] = new() { Host = "localhost:9092", Protocol = "kafka" },
                },
                Channels = new Dictionary<string, AsyncApiChannel>
                {
                    ["shared"] = shared,
                    ["onRemote"] = onRemote,
                },
            },
        };

        // Act
        AsyncApiProtocolFilter.Apply(document, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "kafka" });

        // Assert
        document.Servers.Keys.ShouldBe(["remote"]);
        document.Channels.Keys.ShouldBe(["orders", "remote"], ignoreOrder: true);
        document.Channels["orders"].ShouldBeOfType<AsyncApiChannelReference>().Reference.Reference
            .ShouldBe("#/components/channels/shared");
        onRemote.Servers.Select(server => server.Reference.Reference).ShouldBe(["#/servers/remote"]);
    }

    [Fact]
    public void Apply_ComponentOperationChains_RemovesOnlyOperationsOnFilteredChannels()
    {
        // Arrange
        var kept = OperationOn("#/channels/kept");
        kept.Reply = new AsyncApiOperationReply { Channel = new AsyncApiChannelReference("#/channels/removed") };
        var document = new AsyncApiDocument
        {
            Servers = new Dictionary<string, AsyncApiServer>
            {
                ["broker"] = new() { Host = "localhost:9092", Protocol = "kafka" },
                ["queues"] = new() { Host = "localhost:1883", Protocol = "mqtt" },
            },
            Channels = new Dictionary<string, AsyncApiChannel>
            {
                ["kept"] = ChannelOn("#/servers/broker"),
                ["removed"] = new AsyncApiChannelReference("#/components/channels/removed"),
            },
            Operations = new Dictionary<string, AsyncApiOperation>
            {
                ["kept"] = new AsyncApiOperationReference("#/components/operations/kept"),
                ["removed"] = new AsyncApiOperationReference("#/components/operations/alias"),
            },
            Components = new AsyncApiComponents
            {
                Channels = new Dictionary<string, AsyncApiChannel> { ["removed"] = ChannelOn("#/servers/queues") },
                Operations = new Dictionary<string, AsyncApiOperation>
                {
                    ["kept"] = kept,
                    ["removed"] = OperationOn("#/channels/removed"),
                    ["alias"] = new AsyncApiOperationReference("#/components/operations/removed"),
                },
            },
        };

        // Act
        AsyncApiProtocolFilter.Apply(document, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "kafka" });
        AsyncApiReplyReconciler.Apply(document);

        // Assert
        document.Operations.Keys.ShouldBe(["kept"]);
        document.Components.Operations.Keys.ShouldBe(["kept"]);
        document.Operations["kept"].ShouldBeOfType<AsyncApiOperationReference>().Reference.Reference
            .ShouldBe("#/components/operations/kept");
        kept.Reply.ShouldBeNull();
        var json = AsyncApiSerializationHelper.SerializeV3ToJson(document);
        json.ShouldNotContain("#/channels/removed");
        json.ShouldNotContain("#/servers/queues");
    }

    private static AsyncApiChannel ChannelOn(params string[] servers)
    {
        var channel = new AsyncApiChannel();
        foreach (var server in servers)
        {
            channel.Servers.Add(new AsyncApiServerReference(server));
        }

        return channel;
    }

    private static AsyncApiOperation OperationOn(string channel) =>
        new() { Action = AsyncApiAction.Send, Channel = new AsyncApiChannelReference(channel) };

    private static async Task<AsyncApiDocument> GetDocumentAsync(Action<AsyncApiOptions> configure)
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAsyncApi(DocumentName, options =>
        {
            // Classes without a document name join every document, so keep only this test's class.
            options.AddMemberFilter((type, _) => type.Type == typeof(Channels))
                .AddServer("broker", "localhost:9092", "kafka")
                .AddServer("queues", "sqs.eu-west-1.amazonaws.com", "sqs")
                .AddChannelBinding("stock/changed", new KafkaChannelBinding { Topic = "stock" })
                .AddDocumentTransformer((document, _, _) =>
                {
                    var late = new AsyncApiChannel { Address = "late" };
                    late.Servers.Add(new AsyncApiServerReference("#/servers/queues"));
                    document.Channels["late"] = late;
                    document.Operations["lateOperation"] = new AsyncApiOperation
                    {
                        Action = AsyncApiAction.Send,
                        Channel = new AsyncApiChannelReference("#/channels/late"),
                    };
                    return Task.CompletedTask;
                });
            configure(options);
        });

        await using var app = builder.Build();
        await app.StartAsync();

        var document = await app.Services.GetRequiredKeyedService<IAsyncApiDocumentProvider>(DocumentName)
            .GetAsyncApiDocumentAsync();
        await app.StopAsync();

        return document;
    }
}
