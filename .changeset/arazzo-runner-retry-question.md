---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

When a `retry` action asks again, the Arazzo runner also compares which question was answered. A yes to rejecting an order counted as the same answer as the earlier yes to approving it, and the order was approved again.
