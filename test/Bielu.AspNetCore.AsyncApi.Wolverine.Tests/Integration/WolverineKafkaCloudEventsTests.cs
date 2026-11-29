using System.Text.Json.Nodes;
using Bielu.AspNetCore.AsyncApi.Extensions;
using Bielu.AspNetCore.AsyncApi.Wolverine.Tests.Fixtures;
using Confluent.Kafka;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Wolverine;
using Wolverine.Kafka;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Wolverine.Tests.Integration;

/// <summary>
/// Publishes with <c>InteropWithCloudEvents()</c> through a real Kafka broker and checks what arrives against the
/// generated document: the topic is the channel's address, and the record is the CloudEvents envelope the
/// message's payload describes. The unit-level tests in <see cref="WolverineCloudEventsTests"/> only compare the
/// document with Wolverine's configuration; this one compares it with the bytes on the wire.
/// </summary>
public class WolverineKafkaCloudEventsTests(KafkaFixture kafka) : IClassFixture<KafkaFixture>
{
    private const string ServiceName = "pricing-service";
    private const string Topic = "price-changes";
    private const string MessageName = "pricing.price-changed";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    [DockerFact]
    public async Task InteropWithCloudEvents_PublishedRecord_MatchesTheGeneratedDocument()
    {
        // Arrange
        var sent = new PriceChanged("SKU-42", 19.99m, "EUR");
        await using var app = await StartAppAsync();
        var document = await GetDocumentAsync(app);
        var message = document["components"]!["messages"]![MessageName]!;
        var address = ChannelAddress(document, MessageName);

        // Act
        using var consumer = Subscribe(address);
        var received = await PublishUntilReceivedAsync(app, sent);
        var record = consumer.Consume(Timeout) ?? throw new TimeoutException($"Nothing arrived on {address}.");

        // Assert: the topic
        address.ShouldBe(Topic);
        record.Topic.ShouldBe(address);

        // Assert: the envelope is the one the message describes
        message["contentType"]!.GetValue<string>().ShouldBe("application/cloudevents+json");
        var payload = message["payload"]!;
        var envelope = JsonNode.Parse(record.Message.Value)!.AsObject();
        var properties = payload["properties"]!.AsObject();
        foreach (var required in payload["required"]!.AsArray().Select(r => r!.GetValue<string>()))
        {
            envelope.ContainsKey(required).ShouldBeTrue($"the record has no '{required}', which the document requires");
        }

        foreach (var (name, value) in envelope)
        {
            properties.ContainsKey(name).ShouldBeTrue($"the record's '{name}' is not in the document");
            if (properties[name]!["type"]?.GetValue<string>() == "string")
            {
                value?.GetValueKind().ShouldBe(System.Text.Json.JsonValueKind.String,
                    $"the record's '{name}' is {value?.ToJsonString() ?? "null"}, but the document says it is a string");
            }
        }

        foreach (var (name, schema) in properties)
        {
            if (schema!["const"] is { } constant)
            {
                envelope[name]?.GetValue<string>().ShouldBe(constant.GetValue<string>(), $"'{name}'");
            }
        }

        // Assert: the CloudEvents type and attributes
        envelope["type"]!.GetValue<string>().ShouldBe(MessageName);
        envelope["source"]!.GetValue<string>().ShouldBe(ServiceName);
        envelope["specversion"]!.GetValue<string>().ShouldBe("1.0");

        // Assert: the data is the message's schema
        var schemaName = properties["data"]!["$ref"]!.GetValue<string>().Split('/')[^1];
        var dataSchema = document["components"]!["schemas"]![schemaName]!["properties"]!.AsObject();
        var data = envelope["data"]!.AsObject();
        data.Select(p => p.Key).Order().ShouldBe(dataSchema.Select(p => p.Key).Order());
        data["sku"]!.GetValue<string>().ShouldBe(sent.Sku);
        data["price"]!.GetValue<decimal>().ShouldBe(sent.Price);
        data["currency"]!.GetValue<string>().ShouldBe(sent.Currency);

        // Assert: a Wolverine listener reading CloudEvents gets the message back
        received.ShouldBe(sent);
    }

    private async Task<WebApplication> StartAppAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<ReceivedPriceChanges>();
        builder.Host.UseWolverine(opts =>
        {
            opts.ServiceName = ServiceName;
            opts.ApplicationAssembly = typeof(WolverineKafkaCloudEventsTests).Assembly;
            opts.Discovery.IncludeType(typeof(PriceChangedRecorder));

            opts.UseKafka(kafka.BootstrapServers).AutoProvision();
            opts.PublishMessage<PriceChanged>().ToKafkaTopic(Topic).InteropWithCloudEvents();
            opts.ListenToKafkaTopic(Topic).InteropWithCloudEvents();
        });
        builder.Services.AddAsyncApi("pricing", options =>
        {
            options.AddServer("kafka", kafka.BootstrapServers, "kafka");
            options.AddWolverine(wolverine => wolverine.IncludeSchemes("kafka").DescribeCloudEvents());
        });

        var app = builder.Build();
        app.MapAsyncApi();
        await app.StartAsync();
        return app;
    }

    /// <summary>
    /// Publishes <paramref name="message"/> until Wolverine's own listener has handled it. The listener starts at
    /// the end of the topic once its partitions are assigned, which can be after the first publish; its consumer
    /// settings are not touched to avoid that, since WolverineFx 6 configures Confluent.Kafka and 7 Dekaf.
    /// </summary>
    private static async Task<PriceChanged> PublishUntilReceivedAsync(WebApplication app, PriceChanged message)
    {
        var bus = app.Services.GetRequiredService<IMessageBus>();
        var received = app.Services.GetRequiredService<ReceivedPriceChanges>().First;
        using var deadline = new CancellationTokenSource(Timeout);
        while (!received.IsCompleted)
        {
            if (deadline.IsCancellationRequested)
            {
                throw new TimeoutException($"Wolverine's listener did not receive the message within {Timeout}.");
            }

            await bus.PublishAsync(message);
            await Task.WhenAny(received, Task.Delay(TimeSpan.FromSeconds(2), deadline.Token)).ConfigureAwait(false);
        }

        return await received;
    }

    private static async Task<JsonNode> GetDocumentAsync(WebApplication app)
    {
        using var client = app.GetTestClient();
        var json = await client.GetStringAsync("/asyncapi/pricing.json");
        return JsonNode.Parse(json)!;
    }

    /// <summary>The address of the channel that carries the message with the given component key.</summary>
    private static string ChannelAddress(JsonNode document, string messageKey) =>
        document["channels"]!.AsObject()
            .Single(channel => channel.Value!["messages"]?.AsObject()
                .Any(m => m.Value!["$ref"]!.GetValue<string>() == $"#/components/messages/{messageKey}") == true)
            .Value!["address"]!.GetValue<string>();

    /// <summary>A plain Kafka consumer, outside Wolverine, that reads the topic from its start.</summary>
    private IConsumer<Ignore, string> Subscribe(string topic)
    {
        var consumer = new ConsumerBuilder<Ignore, string>(new ConsumerConfig
        {
            BootstrapServers = kafka.BootstrapServers,
            GroupId = $"asyncapi-check-{Guid.NewGuid():N}",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
        }).SetValueDeserializer(Deserializers.Utf8).Build();
        consumer.Subscribe(topic);
        return consumer;
    }
}
