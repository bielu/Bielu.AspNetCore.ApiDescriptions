# From Saunter

Saunter generated AsyncAPI 2 documents with its own object model and UI. Migrate directly to the current version; there is no reason to stop at 1.x or 2.x.

## Packages

Remove `Saunter`. Add:

```bash
dotnet add package Bielu.AspNetCore.AsyncApi      # generation and MapAsyncApi()
dotnet add package Scalar.AspNetCore              # the UI, replacing Saunter's
```

A class library that only declares channels needs `Bielu.AspNetCore.AsyncApi.Attributes`. The application must reference that library for its channels to be found; Saunter's `AssemblyMarkerTypes` has no equivalent.

## Code

| Saunter | Current |
| --- | --- |
| `using Saunter.Attributes;` | `using Bielu.AspNetCore.AsyncApi.Attributes;` |
| `using Saunter.AsyncApiSchema.v2;` | `using ByteBard.AsyncAPI.Models;` (types gain an `AsyncApi` prefix: `Info` → `AsyncApiInfo`, `Server` → `AsyncApiServer`; constructors are parameterless, so use object initializers) |
| `services.AddAsyncApiSchemaGeneration(o => { o.AsyncApi = new AsyncApiDocument { Info = new Info("My API", "1.0.0") }; })` | `builder.Services.AddAsyncApi(o => o.WithInfo("My API", "1.0.0"));` |
| `o.AsyncApi.Servers["mosquitto"] = new Server("test.mosquitto.org", "mqtt")` | `o.AddServer("mosquitto", "test.mosquitto.org", "mqtt")` |
| `o.AssemblyMarkerTypes = ...` | Remove; see Packages |
| `endpoints.MapAsyncApiDocuments();` | `app.MapAsyncApi();` (serves `/asyncapi/v1.json`) |
| `endpoints.MapAsyncApiUi();` | `app.MapScalarApiReference(o => o.AddAsyncApiDocument("v1", "My API", "/asyncapi/v1.json"));` |
| `[PublishOperation(typeof(T))]` | `[ReceiveOperation(typeof(T))]` |
| `[SubscribeOperation(typeof(T))]` | `[SendOperation(typeof(T))]` |

`[AsyncApi]`, `[Channel]`, `[ChannelParameter]` and `[Message]` keep their names. The output is AsyncAPI 3 by default; if consumers still need an AsyncAPI 2 document, set `AsyncApiVersion = AsyncApiVersion.AsyncApi2_0` on the options and check the result, since 2.6 output gets less coverage.

The before/after diff from SKILL.md compares a Saunter document with the new one; expect more differences than an in-family upgrade (the AsyncAPI version, every operation, channel and message key naming), so review it rather than gate on it.
