using System.Text;
using Bielu.AspNetCore.AsyncApi.Scalar.Broker.Kafka;
using Confluent.Kafka;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Scalar.Broker.Tests.Unit;

/// <summary>What the bridge makes of a consumed message. Nothing here contacts a cluster.</summary>
public class KafkaBrokerBridgeReadTests
{
    // Not valid UTF-8, as the prefix and body of an Avro message rarely are.
    private static readonly byte[] Binary = [0, 0, 0, 0, 7, 0xFF, 0xFE];

    private static ConsumeResult<string?, byte[]?> Consumed(byte[]? value) => new()
    {
        Topic = "orders",
        Partition = 2,
        Offset = 5,
        Message = new Message<string?, byte[]?>
        {
            Key = "A-1",
            Value = value,
            Headers = [new Header("type", "placed"u8.ToArray())],
            Timestamp = new Timestamp(new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)),
        },
    };

    private static async Task<BrokerMessage> ReadAsync(byte[]? value, KafkaConnectionOptions options)
    {
        await using var bridge = new KafkaBrokerBridge("localhost:9092", options);
        return await bridge.ReadAsync(Consumed(value), CancellationToken.None);
    }

    [Fact]
    public async Task ReadAsync_WithoutReader_ReadsUtf8AndKeepsTheRest()
    {
        // Act
        var message = await ReadAsync(Encoding.UTF8.GetBytes("""{"name":"Żółć"}"""), new KafkaConnectionOptions());

        // Assert
        message.Payload.ShouldBe("""{"name":"Żółć"}""");
        (message.Channel, message.Key, message.Partition, message.Offset).ShouldBe(("orders", "A-1", 2, 5L));
        message.Headers["type"].ShouldBe("placed");
        message.Timestamp.ShouldBe(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task ReadAsync_WithReader_GivesItTheBytesAndShowsWhatItReturns()
    {
        // Arrange
        KafkaPayload? given = null;
        var options = new KafkaConnectionOptions
        {
            ReadPayload = (payload, _) =>
            {
                given = payload;
                return ValueTask.FromResult<string?>("""{"orderId":"A-1"}""");
            },
        };

        // Act
        var message = await ReadAsync(Binary, options);

        // Assert
        message.Payload.ShouldBe("""{"orderId":"A-1"}""");
        given.ShouldNotBeNull();
        given.Topic.ShouldBe("orders");
        given.Headers["type"].ShouldBe("placed");
        given.Value.ToArray().ShouldBe(Binary);
    }

    [Fact]
    public async Task ReadAsync_ReaderReturnsNull_ReadsUtf8()
    {
        // Arrange
        var options = new KafkaConnectionOptions { ReadPayload = (_, _) => ValueTask.FromResult<string?>(null) };

        // Act & Assert
        (await ReadAsync("plain"u8.ToArray(), options)).Payload.ShouldBe("plain");
    }

    [Fact]
    public async Task ReadAsync_ReaderThrows_SaysWhyInsteadOfEndingTheTail()
    {
        // Arrange
        var options = new KafkaConnectionOptions { ReadPayload = (_, _) => throw new InvalidDataException("unknown schema 7") };

        // Act & Assert
        (await ReadAsync(Binary, options)).Payload.ShouldBe("<7 bytes, not read: unknown schema 7>");
    }

    [Fact]
    public async Task ReadAsync_Cancelled_IsNotAMessageThatCannotBeRead()
    {
        // Arrange
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var options = new KafkaConnectionOptions { ReadPayload = (_, token) => ValueTask.FromCanceled<string?>(token) };
        await using var bridge = new KafkaBrokerBridge("localhost:9092", options);

        // Act & Assert
        await Should.ThrowAsync<OperationCanceledException>(() => bridge.ReadAsync(Consumed(Binary), cancelled.Token));
    }

    [Fact]
    public async Task ReadAsync_Tombstone_DoesNotReachTheReader()
    {
        // Arrange
        var options = new KafkaConnectionOptions { ReadPayload = (_, _) => throw new InvalidOperationException() };

        // Act & Assert
        (await ReadAsync(null, options)).Payload.ShouldBeNull();
    }
}
