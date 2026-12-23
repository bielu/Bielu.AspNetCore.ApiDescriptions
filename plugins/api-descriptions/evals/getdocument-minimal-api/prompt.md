---
tags: [asyncapi]
max_turns: 8
allowed_tools: [Read, Glob, Grep, Skill]
---

My app is a minimal API (`var builder = WebApplication.CreateBuilder(args); ... app.Run();`, no Startup class) that uses Bielu.AspNetCore.AsyncApi. In CI I want to write its AsyncAPI document to a file without running the app as a server. Should I use `dotnet asyncapi getdocument`? Give me the setup. Be brief.
