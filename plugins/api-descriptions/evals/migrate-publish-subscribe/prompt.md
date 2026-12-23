---
tags: [migration]
max_turns: 8
allowed_tools: [Read, Glob, Grep, Skill]
---

I'm upgrading this handler from Bielu.AspNetCore.AsyncApi 1.4 to the latest 3.x. Rewrite it for 3.x and tell me what else the upgrade changes about its operations. Be brief.

```csharp
using Bielu.AspNetCore.AsyncApi.Attributes.Attributes;

[AsyncApi]
public class LightHandlers
{
    [Channel("light.measured")]
    [PublishOperation(typeof(LightMeasuredEvent))]
    public void OnMeasured(LightMeasuredEvent message) { }

    [Channel("light.dim")]
    [SubscribeOperation(typeof(DimLightCommand))]
    public void Dim(DimLightCommand command) { }
}
```
