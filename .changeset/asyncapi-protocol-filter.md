---
"bielu-aspnetcore-asyncapi": minor
---

`AsyncApiOptions.AddIncludedProtocol("kafka")` (or the `IncludedProtocols` set) narrows a document to the servers of the listed protocols and the channels on them. A channel without servers is kept only when it has a binding of one of the protocols. Operations on removed channels are removed too. The filter runs after the document transformers, so it also covers channels that integrations such as Wolverine add.
