# Migrating to 3.0

3.0 removes API that 2.x marked obsolete, and changes what some documents contain and which documents count as valid, so some changes show up as compile errors and others only at runtime. The [changelog](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/blob/main/CHANGELOG.md) lists every change.

> [!TIP]
> Working with a coding agent? The `api-descriptions-migration` skill teaches Claude Code, Codex and other agents to carry out this upgrade. See [Agent skills](agent-skills.md) to install it.

## Checklist

1. Update every `Bielu.*` package to 3.0. They are versioned together, so mixing 2.x and 3.0 packages isn't supported.
2. If your app references `Scalar.AspNetCore` directly, update it to 3.0.1 or later. The 3.0 Scalar packages (`Bielu.AspNetCore.AsyncApi.Scalar*`, `Bielu.AspNetCore.Arazzo.Scalar`) depend on 3.0.1, the first release with the Scalar plugin API the Arazzo plugin uses. A direct 2.x reference makes restore fail with a package downgrade error (NU1605).
3. Validate your Arazzo documents against 3.0; see [Stricter Arazzo validation](#stricter-arazzo-validation). Starting the app checks a document only if source-reference validation is on (`ValidateSourceReferencesOnStartup`, the default) and the document has a self-wired source (`AddAsyncApiSource` or `AddOpenApiSource`). For any other document, run `dotnet arazzo validate` on it, or generate it at build time (`dotnet getdocument`).
4. Fix the compile errors from the [removed members](#removed-members).
5. If you use `AddAsyncApiForApiVersions()`, check each version's AsyncAPI document; see [API versioning: documents are filtered by version](#api-versioning-documents-are-filtered-by-version).

## Stricter Arazzo validation

`ArazzoValidator` now rejects documents the Arazzo Specification does not allow. It runs in `dotnet arazzo validate`, and whenever `AddArazzo` builds a document, so an invalid document also fails `dotnet getdocument` and the request for it (`MapArazzo`). It fails app startup only when startup builds the document: with `ValidateSourceReferencesOnStartup` on (the default) and at least one self-wired source.

| Now an error | Fix |
|--------------|-----|
| An output (step or workflow) whose value is a literal, such as `"outputs": { "count": 3 }` | Outputs are runtime expressions or Selector Objects: use an expression such as `$response.body#/count` |
| A Selector Object (as a parameter value, payload, payload replacement value or output) in a document declaring `arazzo: 1.0.x` | Declare `1.1.0` (`ArazzoOptions.Version = ArazzoVersion.V1_1`, the default), or use a runtime expression |
| `parameters` on a success or failure action (inline or in `components`) in a `1.0.x` document | Declare `1.1.0`, which added them, or drop them |
| An `in` on a success or failure action parameter. These parameters go to the workflow the action names, so the spec forbids `in` | Remove `in` |
| `targetSelectorType` on a payload replacement in a `1.0.x` document | Declare `1.1.0`, or drop it |
| In a `1.0.x` document, the other 1.1 additions: an `asyncapi` source description; the `channelPath`, `action`, `correlationId`, `timeout` or `dependsOn` step fields; the `querystring` parameter location; the `jsonpointer` criterion type or the `rfc9535` JSONPath version | Declare `1.1.0`. A document that uses AsyncAPI steps already needs 1.1, which introduced them |
| `$self` in a `1.0.x` document, or a `$self` with a `#fragment` | Declare `1.1.0`; remove the fragment |
| A Reusable Object (`$components.{kind}.{name}`) that names no entry, or an entry of another kind (a `successActions` reference in `onFailure`, say), or a workflow `inputs` `$ref` to a missing `#/components/inputs/{name}` | Add the component, or fix the reference |
| An output name outside `^[a-zA-Z0-9.\-_]+$`, such as one with a space or a `/`. `ArazzoStepBuilder.Output` now throws for one, as the workflow builder already did | Rename the output, and the `$steps.{id}.outputs.{name}` expressions that read it |
| `value` on a reference to anything but a parameter | Remove `value`; only a parameter reference can override its value |
| A component parameter or action that is invalid the way an inline one would be (a `goto` action with no target, an unknown parameter `in`) | Fix the component |

## API versioning: documents are filtered by version

In 2.x, `AddAsyncApiForApiVersions()` gave every version's document every channel. In 3.0 each version's document holds only the declarations of that version, as described in [One document per API version](multiple-documents.md#5-one-document-per-api-version):

- A versioned controller action or minimal API handler follows the version metadata Asp.Versioning gives its endpoint, conventions included.
- Any other `[AsyncApi]` class or method follows its `[ApiVersion]`, `[MapToApiVersion]` and `[ApiVersionNeutral]` attributes, a method's own winning over its class's.
- Version-neutral and unversioned declarations stay in every document.

What to check:

- A channel that is missing from a version it belongs to: declare that version on its class or method, or mark it `[ApiVersionNeutral]` to keep it in every version.
- An unversioned controller in an app with `AssumeDefaultVersionWhenUnspecified`: Asp.Versioning maps it to the default version, so its channels now appear only in that version's document. Mark it `[ApiVersionNeutral]` if it belongs to all of them.
- `AddIncludedChannel` calls in the `configure` callback that only existed to work around the missing filtering can go.

## Removed members

| Removed | Use instead |
|---------|-------------|
| `AsyncApiOptions.DocumentRoutePattern` (obsolete since 2.0; nothing read it) | Nothing: the route is the pattern passed to `MapAsyncApi(pattern)` |
| `[PublishOperation]` (obsolete since 2.0) | `[ReceiveOperation]`: a 2.x publish operation is one where the application receives |
| `[SubscribeOperation]` (obsolete since 2.0) | `[SendOperation]`: a 2.x subscribe operation is one where the application sends |

## Typed Arazzo source resolvers

`IArazzoSourceResolver` gains `DocumentType`, and the new `ArazzoSourceResolver<TDocument>` base class implements the interface for one document type: override `SourceType` and the typed `TryResolve*` methods, and the base class checks the document's type for you. A document of the wrong type now throws `ArgumentException` naming both types, instead of quietly resolving nothing.

- A custom resolver: derive from `ArazzoSourceResolver<TDocument>` instead of implementing `IArazzoSourceResolver` directly. `TryResolveOperationPath` and `TryResolveChannelPath` are virtual and return `false` unless overridden.
- Code that calls `AsyncApiSourceResolver` or `OpenApiSourceResolver` directly: their methods now take an `AsyncApiDocument` or an `OpenApiDocument` rather than `object`. `ArazzoWorkspace` is unchanged.

## Typed Arazzo values

`ArazzoStepAction`, `ArazzoParameterLocation`, `ArazzoSourceDescriptionType`, `ArazzoSuccessActionType` and `ArazzoFailureActionType` were static classes of `string` constants. They are now `readonly record struct`s, and the model properties that hold them use those types: `ArazzoStep.Action`, `ArazzoParameter.In`, `ArazzoSourceDescription.Type`, `ArazzoSuccessAction.Type` and `ArazzoFailureAction.Type`. A string converts to them implicitly, so most code compiles unchanged:

```csharp
step.Action = ArazzoStepAction.Receive;    // as before
step.Action = "receive";                   // as before, through the implicit conversion
if (step.Action == ArazzoStepAction.Send)  // as before
```

What needs a change:

| 2.x | 3.0 |
|-----|-----|
| `string action = step.Action;` | `string? action = step.Action?.Value;` (there is no implicit conversion back to `string`, which would make `==` ambiguous) |
| `case ArazzoStepAction.Send:` in a `switch` | The values are static properties now, not constants: compare with `==`, or switch on `.Value` |
| `cond ? ArazzoStepAction.Send : null` | `cond ? ArazzoStepAction.Send : (ArazzoStepAction?)null`. Without the cast, `null` goes through the conversion from `string` and throws `ArgumentNullException` |

`ArazzoStepBuilder.Channel`, both builders' `Parameter(name, expression, location)` and `ArazzoOptions.AddSourceDescription` take the typed values; string arguments still convert. A value outside the specification, such as `"publish"`, still reads and writes as before and is reported by `ArazzoValidator`; `IsKnown` says whether a value is one the specification defines. `ArazzoCriterionType` is unchanged, since a criterion's type is already an `ArazzoSelectorType`.
