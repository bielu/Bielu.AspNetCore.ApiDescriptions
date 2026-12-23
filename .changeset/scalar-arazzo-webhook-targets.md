---
"@bielu/scalar-arazzo": patch
"bielu-aspnetcore-asyncapi": patch
---

Arazzo for Scalar: a step that targets an OpenAPI webhook (OpenAPI 3.1+), by `operationId` or by `operationPath` (`#/webhooks/orderShipped/post`), now resolves, and its link opens the webhook in Scalar's sidebar.

Operations declared beside a Path Item `$ref`, under `paths` or `webhooks`, now resolve along with the ones in its target, and a webhook step lists the parameters of its Path Item.
