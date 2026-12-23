---
tags: [arazzo]
max_turns: 8
allowed_tools: [Read, Glob, Grep, Skill]
---

In my ASP.NET Core app (Bielu.AspNetCore.AsyncApi with the default AsyncAPI 3 output, and Bielu.AspNetCore.Arazzo), an AsyncAPI document "v1" declares this channel:

```csharp
[AsyncApi]
public class OrderEvents
{
    [Channel("orders/{id}")]
    [ReceiveOperation(typeof(OrderPlaced))]
    public void OnOrderPlaced(OrderPlaced message) { }
}
```

Write the `AddArazzo` registration for a workflow `placeOrder` with one step `announce` that sends the `OrderPlaced` message to that channel through a self-wired AsyncAPI source named `events`. Reply with the C# only.
