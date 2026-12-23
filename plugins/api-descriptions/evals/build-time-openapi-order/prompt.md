---
tags: [asyncapi]
max_turns: 8
allowed_tools: [Read, Glob, Grep, Skill]
---

I use Microsoft.Extensions.ApiDescription.Server to write my API documents at build time. Only `MyApi.json` (the OpenAPI document) is written; the AsyncAPI document from Bielu.AspNetCore.AsyncApi is missing. My Program.cs:

```csharp
builder.Services.AddAsyncApi();
builder.Services.AddOpenApi();
var app = builder.Build();
app.MapAsyncApi();
app.MapOpenApi();
```

What is wrong, and what should Program.cs look like? Be brief.
