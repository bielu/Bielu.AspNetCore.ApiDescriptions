---
"bielu-aspnetcore-asyncapi": patch
---

AsyncAPI 2.x documents list every message of a channel's operations. A channel's send (or receive) operations are now written as its one `subscribe` (or `publish`) operation, with each of their messages under `message.oneOf`, instead of only the first operation and its message. This happens when a channel carries several message types, each with an operation of its own, such as several Wolverine routes to one Kafka topic. The written operation keeps a summary or description only when the merged operations share it. A channel with one operation per action is written as before.
