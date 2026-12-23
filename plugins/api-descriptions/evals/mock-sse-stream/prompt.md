---
tags: [asyncapi, scalar]
max_turns: 8
allowed_tools: [Read, Glob, Grep, Skill]
---

My ASP.NET Core app streams price updates to browsers over Server-Sent Events. It is documented with Bielu.AspNetCore.AsyncApi: the endpoint's method has `[SendOperation(typeof(PriceUpdate))]` on a channel whose server protocol is `sse`. I want frontend developers to work against `@scalar/mock-server` instead of the real app. Will the mock stream these price updates from the generated document? If not, what should I do? Be brief.
