# Keeping workflows in step with the APIs, and the dotnet arazzo CLI

A workflow names operations and channels of the APIs it calls. When code renames or removes one, the workflow goes stale without anything failing on its own. Each stage catches it differently:

| Stage | Tool | Needs |
| --- | --- | --- |
| Editor and build | Analyzers BARAZZO006–BARAZZO009 | Nothing; they ship with `Bielu.AspNetCore.Arazzo` |
| App startup | `ValidateSourceReferencesOnStartup` (on by default) | The app to start |
| Build with build-time generation | `dotnet getdocument` starts the app, so startup validation fails the build | Build-time generation configured |
| CI, from files | `dotnet arazzo validate --source` | The OpenAPI and AsyncAPI documents as files |
| Pull request | `dotnet arazzo impact` | The documents before and after the change |

To make BARAZZO009 fail the build rather than warn:

```xml
<PropertyGroup>
  <WarningsAsErrors>$(WarningsAsErrors);BARAZZO009</WarningsAsErrors>
</PropertyGroup>
```

Commit the generated documents and fail CI when the build changes them (`git diff --exit-code -- <docs folder>`), so a pull request shows API and workflow changes together.

## dotnet arazzo

```bash
dotnet tool install -g Bielu.Arazzo.Cli
```

| Command | Use |
| --- | --- |
| `validate --file "workflows/*.yaml" --strict` | Structural validation. Add `--source <name>=<path>` (repeatable) to check step references against OpenAPI or AsyncAPI files, or `--resolve-local-sources` to load sources whose `url` is a relative path to an existing file. `--format json` is available. |
| `lint --file "workflows/*.yaml"` | Style and graph issues `validate` does not cover: missing summaries, awkward identifiers, `dependsOn` cycles, unresolved `dependsOn`, unused components. |
| `diff --base old.yaml --head new.yaml --fail-on-breaking` | Changes between two versions of the Arazzo document: removed workflows or steps, changed targets or actions, changed sources. `--format markdown` for a comment. |
| `impact --file checkout.arazzo.json --base shop=base/openapi.json --head shop=openapi.json --fail-on-breaking --format markdown` | Keeps the Arazzo document fixed and compares two versions of the APIs it calls: a step whose target stops resolving is breaking, a step whose target's definition changed is listed for review. |

All commands exit `0` on success and `1` on failure. `validate` fails on an unresolved reference (and on warnings with `--strict`); `impact` fails on a breaking change only with `--fail-on-breaking`.

Notes:

- A declared source you do not pass with `--source` is skipped and listed; a source name the document does not declare is an error.
- For `impact`, an unqualified `operationId` is looked up in every source given. Qualify it (`$sourceDescriptions.<name>.<operationId>`) or pass every source.
- For other teams' APIs, download their published documents in the job, and run it on a schedule to catch the day a provider changes.

## Impact report on pull requests

A pull request that breaks a workflow also fails the head build through startup validation, so no documents are written to compare. Let the impact job turn the check off through configuration:

```csharp
builder.Services.AddArazzo(options =>
{
    options.ValidateSourceReferencesOnStartup = builder.Configuration.GetValue("Arazzo:ValidateOnStartup", true);
});
```

Then build the base and head commits with `Arazzo__ValidateOnStartup=false`, run `dotnet arazzo impact ... --format markdown`, and post the output as a comment. Keep validation on everywhere else. The full workflow is in <https://apidescriptions.bielu.pl/articles/arazzo/ci.html>.
