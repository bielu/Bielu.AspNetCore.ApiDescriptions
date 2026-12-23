---
type: llm
---

The answer says `AddOpenApi()` must be called before `AddAsyncApi()` (because a later `AddOpenApi()` replaces the document provider that `AddAsyncApi()` set up), and shows Program.cs with `AddOpenApi()` first. Mentioning the BASYNC010 analyzer or the `<Project>_asyncapi-v1.json` file name is a plus but not required. It fails if it blames something else, such as missing MSBuild properties, as the main cause.
