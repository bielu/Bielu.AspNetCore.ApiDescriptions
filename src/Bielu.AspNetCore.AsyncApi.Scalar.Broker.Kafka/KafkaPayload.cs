namespace Bielu.AspNetCore.AsyncApi.Scalar.Broker.Kafka;

/// <summary>
/// The body of a tailed Kafka message as it came from the broker, for
/// <see cref="KafkaConnectionOptions.ReadPayload" /> to turn into text.
/// </summary>
/// <param name="Topic">The topic the message came from.</param>
/// <param name="Headers">The message's headers, as the console shows them.</param>
/// <param name="Value">The bytes of the message's value.</param>
public sealed record KafkaPayload(string Topic, IReadOnlyDictionary<string, string> Headers, ReadOnlyMemory<byte> Value);
