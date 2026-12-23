# 1.x → 2.0

2.0 moved the AsyncAPI object model to ByteBard.AsyncAPI.NET 4.0 and removed API copied from Microsoft.AspNetCore.OpenApi that never applied. Full guide: <https://apidescriptions.bielu.pl/articles/migration-to-2.0.html>.

1. Update every `Bielu.*` package to 2.x.
2. `using Bielu.AspNetCore.AsyncApi.Attributes.Attributes;` → `using Bielu.AspNetCore.AsyncApi.Attributes;` (a plain find-and-replace; the types are unchanged).
3. `[PublishOperation]` → `[ReceiveOperation]`, `[SubscribeOperation]` → `[SendOperation]`, by the table in SKILL.md. The old attributes still compile here with an `[Obsolete]` warning, so handlers can move one at a time, but 3.0 removes them.
4. **Default operation ids change.** An operation without `OperationId` is `{Type}_{Method}_{OperationType}`, and the suffix follows the new names: `_Publish` becomes `_Receive`, `_Subscribe` becomes `_Send`. Update what refers to them (Arazzo `operationId`, generated clients, snapshots), or pin the old id:

   ```csharp
   [ReceiveOperation(typeof(LightMeasuredEvent), OperationId = "LightMeasuredHandler_Handle_Publish")]
   ```

5. Removed and changed members:

   | 1.x | 2.0 |
   | --- | --- |
   | `AsyncApiOptions.ShouldInclude` | Removed (never called). Use `AddIncludedChannel(...)`, `IncludeOnlyChannels`, or a document transformer |
   | `AsyncApiOperationTransformerContext.Description`, `AsyncApiJsonSchemaTransformerContext.ParameterDescription` | Removed |
   | `AsyncApiDocumentTransformerContext.DescriptionGroups` | Removed; resolve `IApiDescriptionGroupCollectionProvider` from `context.ApplicationServices` |
   | `GetOrCreateSchemaAsync(type, parameterDescription, cancellationToken)` | `GetOrCreateSchemaAsync(type, cancellationToken)` |
   | `AsyncApiGeneratorConstants.DefaultAsyncApiVersion` | `AsyncApiGeneratorConstants.DefaultInfoVersion` |
   | `Dictionary<…>`/`List<…>`/`HashSet<…>` typed options and metadata collections | `IDictionary`/`IList`/`IReadOnlyList`/`ISet`; use `var` or the interface type |

6. `AddAsyncApi()` no longer calls `AddEndpointsApiExplorer()`. If Swashbuckle or anything else other than `AddOpenApi()` describes minimal APIs, call `builder.Services.AddEndpointsApiExplorer();` yourself.
7. Code using ByteBard types directly (transformers, bindings) may need updates for ByteBard 4.0. Documents change slightly: WebSockets channel bindings use the `ws` key, Kafka message bindings write `schemaIdLocation`, SQS bindings always write `fifoQueue`.
8. A custom attribute derived from `[SendOperation]`/`[ReceiveOperation]` must be `internal` or `public` for the source generator; otherwise BASYNC011 warns that it is left out.
