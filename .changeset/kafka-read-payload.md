---
"bielu-aspnetcore-asyncapi": minor
---

`KafkaConnectionOptions.ReadPayload` turns the bytes of a tailed Kafka message into text, so the broker console shows, and the Arazzo runner receives, messages in Avro or Protobuf. Without it, messages are read as UTF-8, as before.
