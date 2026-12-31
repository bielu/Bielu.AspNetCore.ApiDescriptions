# Observing others

A workflow often shows messages the reader has no part in: one service publishes an event, another handles it and announces the
result. `Observe` has the [runner](running-workflows.md) wait to see such a message instead of sending it:

```csharp
.Step("publishOrderShipped", step => step
    .Channel("events", "order-shipped", ArazzoStepAction.Send)
    .WithDescription("The warehouse announces that the order has left.")
    .WithCorrelationId("$steps.placeOrder.outputs.orderId")
    .Observe())
.Step("receiveOrderShipped", step => step
    .Channel("events", "order-shipped", ArazzoStepAction.Receive)
    .WithCorrelationId("$steps.placeOrder.outputs.orderId"))
```

- The step waits like one that receives: up to its `timeout`, or 60 seconds. Its message can be read as `$message`, for its
  success criteria and outputs.
- The message stays for the step that receives it. Two steps that observe one channel see the same message, unless a
  `correlationId` tells theirs apart. It matches a message that has the value anywhere: as its key, in a header or in its
  payload. A message with the values of both is seen by both.
- A step that runs again, such as on a `retry`, waits for the next message it hasn't seen yet, as one that receives does.
- It works for both actions, on every channel the runner can listen to: Kafka topics, and what a SignalR hub calls on its
  clients. A step that calls an API, or invokes a workflow, can't be observed and fails.
- Who sends the message is said by an [actor](extensions-actors.md). An actor alone doesn't change what a run does.

## In the document

`Observe` writes an extension on the step, so the document stays valid Arazzo. A runner that doesn't know it carries out the
step's action: it sends the message itself, or receives it and so takes it from a later step. In a document that isn't written with the builder, add it yourself:

```json
"x-observe": true
```
