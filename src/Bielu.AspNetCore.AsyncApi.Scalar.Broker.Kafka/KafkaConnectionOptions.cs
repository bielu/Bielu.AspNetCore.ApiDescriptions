using Confluent.Kafka;

namespace Bielu.AspNetCore.AsyncApi.Scalar.Broker.Kafka;

/// <summary>
/// Per-connection Kafka settings for the broker console bridge.
/// </summary>
public sealed class KafkaConnectionOptions
{
    /// <summary>
    /// Applied to the producer used by <c>POST {path}/publish</c>. Use this for SASL/SSL settings,
    /// client ids, timeouts, and anything else the console should publish with.
    /// </summary>
    public Action<ProducerConfig>? ConfigureProducer { get; set; }

    /// <summary>
    /// Applied to the ephemeral consumer used by <c>GET {path}/tail</c>, after the console's own
    /// defaults.
    /// </summary>
    /// <remarks>
    /// The defaults exist to keep a console from disturbing production traffic: a unique group id
    /// per tail, <see cref="AutoOffsetReset.Latest" />, and auto-commit off. Overriding them —
    /// especially setting a fixed <c>GroupId</c> or re-enabling auto-commit — means opening the
    /// console will move a real consumer group's committed offsets.
    /// </remarks>
    public Action<ConsumerConfig>? ConfigureConsumer { get; set; }

    /// <summary>
    /// Turns the value of a tailed message into text, for topics that carry something else than text, such as Avro or
    /// Protobuf. Return JSON to have the console format it and Arazzo workflows read its fields, or <see langword="null" />
    /// for a message to be read as UTF-8, which every message is when this isn't set.
    /// </summary>
    /// <remarks>
    /// A message this throws for is shown as its length and the exception's message, and tailing goes on. Called for
    /// one message at a time per tail, but by several tails at once. Publishing always sends text.
    /// </remarks>
    /// <example>
    /// <code>
    /// connection.ReadPayload = (payload, _) => ValueTask.FromResult(
    ///     payload.Topic == "orders" ? OrderPlaced.Decode(payload.Value).ToJson() : null);
    /// </code>
    /// </example>
    public Func<KafkaPayload, CancellationToken, ValueTask<string?>>? ReadPayload { get; set; }
}
