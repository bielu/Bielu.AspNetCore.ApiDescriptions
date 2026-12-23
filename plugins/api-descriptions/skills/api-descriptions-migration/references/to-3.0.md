# 2.x → 3.0

3.0 removes what 2.x marked obsolete and validates Arazzo more strictly; some changes are compile errors, others only show at runtime. Full guide: <https://apidescriptions.bielu.pl/articles/migration-to-3.0.html>.

1. Update every `Bielu.*` package to 3.x.
2. A direct `Scalar.AspNetCore` reference must be 3.0.1 or later; an older one fails restore with NU1605 (package downgrade).
3. Removed members:

   | Removed | Use instead |
   | --- | --- |
   | `[PublishOperation]` | `[ReceiveOperation]` |
   | `[SubscribeOperation]` | `[SendOperation]` |
   | `AsyncApiOptions.DocumentRoutePattern` | Nothing; the route is the pattern passed to `MapAsyncApi(pattern)` |

   If the 2.x build still had `[Obsolete]` warnings for the operation attributes, map them by the table in SKILL.md now; the 2.0 operation-id change applies if this skips 2.x.

4. **API versioning.** With `AddAsyncApiForApiVersions()`, each version's document now holds only that version's declarations (2.x put every channel in every document). A channel missing from a version: declare the version on its class or method (`[ApiVersion]`, `[MapToApiVersion]`), or mark it `[ApiVersionNeutral]`. Unversioned controllers under `AssumeDefaultVersionWhenUnspecified` now appear only in the default version. `AddIncludedChannel` calls that worked around the old behaviour can go.
5. **Arazzo validation is stricter**, in `dotnet arazzo validate`, `dotnet getdocument`, `MapArazzo` requests, and at startup when `ValidateSourceReferencesOnStartup` is on and a source is self-wired. Common fixes:
   - a literal output value → a runtime expression such as `$response.body#/count`;
   - 1.1 features (AsyncAPI sources and steps, `channelPath`, `action`, `dependsOn`, Selector Objects, action `parameters`, `$self`) in a document declaring `arazzo: 1.0.x` → declare 1.1.0 (`ArazzoOptions.Version = ArazzoVersion.V1_1`, the default);
   - `in` on a success/failure action parameter → remove it;
   - a `$components.{kind}.{name}` reference to a missing entry → add the component or fix the reference;
   - an output name outside `^[a-zA-Z0-9.\-_]+$` → rename it and the `$steps.{id}.outputs.{name}` expressions that read it.
6. **Typed Arazzo values.** `ArazzoStepAction`, `ArazzoParameterLocation`, `ArazzoSourceDescriptionType`, `ArazzoSuccessActionType` and `ArazzoFailureActionType` are `readonly record struct`s now. Strings still convert to them, but:
   - `string action = step.Action;` → `string? action = step.Action?.Value;`
   - `case ArazzoStepAction.Send:` → compare with `==`, or switch on `.Value`
   - `cond ? ArazzoStepAction.Send : null` → `cond ? ArazzoStepAction.Send : (ArazzoStepAction?)null`
7. **Custom Arazzo source resolvers** derive from `ArazzoSourceResolver<TDocument>` instead of implementing `IArazzoSourceResolver` directly; `AsyncApiSourceResolver`/`OpenApiSourceResolver` methods take typed documents.
