---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner only uses a broker connection named like a server of the channel that speaks the same protocol. In a document with Kafka and MQTT servers, a Kafka message could go to a connection named like the MQTT server.
