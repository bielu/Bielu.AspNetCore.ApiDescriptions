---
tags: [asyncapi]
max_turns: 8
allowed_tools: [Read, Glob, Grep, Skill]
---

My ASP.NET Core app uses Bielu.AspNetCore.AsyncApi. Add the AsyncAPI attributes to this SignalR hub so the generated document describes it. Clients call `SendMessage` on the hub; the hub pushes `ReceiveMessage` to clients through the typed client interface.

```csharp
public interface IChatClient
{
    Task ReceiveMessage(ChatMessage message);
}

public class ChatHub : Hub<IChatClient>
{
    public Task SendMessage(ChatMessage message) => Clients.All.ReceiveMessage(message);
}
```

Reply with the annotated code only.
