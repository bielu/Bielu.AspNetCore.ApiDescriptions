---
"@bielu/scalar-arazzo": minor
"bielu-aspnetcore-asyncapi": patch
---

The Data flow view tags each value on an arrow with where it comes from, in its own colour: `body` or `header` of an HTTP response, `HTTP` for `$statusCode`, `$url`, `$method` and `$request.*`, `payload` of a message, a message header named by the protocol of its channel (`kafka header`, `sqs header`, or `message header`), or `input`. The legend lists the tags in use, and the flow details gain a Kind line; an HTTP call value gets the schema its kind has (a status code is an integer).
