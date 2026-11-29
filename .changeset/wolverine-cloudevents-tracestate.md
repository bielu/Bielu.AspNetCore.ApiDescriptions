---
"bielu-aspnetcore-asyncapi": patch
---

The CloudEvents envelope `DescribeCloudEvents()` documents for Wolverine now declares `tracestate`, which Wolverine's `CloudEventsMapper` writes on every event alongside `traceparent`. A publish/consume test against a Kafka 4 broker now checks the topic, the CloudEvents attributes and the payload Wolverine sends with `InteropWithCloudEvents()` against the generated document, on WolverineFx 6 and 7.
