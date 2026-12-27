# Actors

The [Sequence view](scalar.md#sequence) and the [LikeC4 diagrams](../likec4.md#arazzo-workflows-as-dynamic-views) draw who
talks to whom. Two extensions say who makes a step's call.

## Who makes a call

Arazzo has no field for who makes a step's call, since the workflow's runner
makes them all, so every arrow starts at the client. To draw calls services make to each other (the orders
service asking the payment gateway to authorize a payment), set `ActorExtension` (such as `x-actor`) and
name the caller on the step, or on its workflow for all of its steps. A source description's name puts the
call on that source's lane; any other name gets a lane of its own. The step's request, message or workflow
call then starts from that lane, and its response or delivered message goes back to it. A stage's steps take
the actor of the step invoking their workflow unless they, or their workflow, name one. The client's lane is
left out when no step is the client's. The extension only changes the drawing: a runner still makes every
call itself.

```csharp
options.AddWorkflow("capturePayment", workflow => workflow
    .Step("authorize", step => step
        .Operation("authorizePayment")
        .WithExtension("x-actor", "orders")));      // the orders service calls, not the client

app.MapScalarApiReference(scalar => scalar
    .AddArazzoDocument("v1", "Workflows")
    .WithArazzoOptions(arazzo =>
    {
        arazzo.ActorExtension = "x-actor";
        arazzo.ActorsExtension = "x-actors";
    }));
```

## Naming the actors

With `ActorsExtension` (such as `x-actors`), the document can also hold an actor registry: actor name →
`{ "title", "description", "client" }`. A lane it lists (a source description's lane by the source's name)
is titled after it, with the description in its tooltip, and comes first, in the registry's order. The entry
with `"client": true` names the client: its title replaces "Client", and the steps without an actor, or
naming it, are on its lane.

```json
"x-actors": {
  "storefront": { "title": "Storefront", "client": true },
  "orders": { "title": "Orders service" },
  "payments": { "title": "Payment gateway", "description": "Authorizes and captures card payments." }
}
```

## Which names to use

The Scalar view reads the names its options give it, and none until they are set. LikeC4 always reads `x-actor` and
`x-actors`, so use those two to have both draw the same picture.

An `actor` field is proposed for Arazzo itself in
[Arazzo-Specification#651](https://github.com/OAI/Arazzo-Specification/issues/651).
