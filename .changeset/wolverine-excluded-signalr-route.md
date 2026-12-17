---
"bielu-aspnetcore-asyncapi": patch
---

A Wolverine SignalR route that the document's tag filters leave out no longer needs a mapped Wolverine hub. Reserving stable channel keys tried to resolve every endpoint's address, so a Kafka-only document filtered with `AddIncludedTag` threw `InvalidOperationException` when an untagged message was routed to an unmapped SignalR hub. A route the document does describe still throws, as before.
