---
name: api-descriptions-migration
description: Upgrades an application to the current Bielu.AspNetCore.AsyncApi / Bielu.AspNetCore.Arazzo major version, or migrates it from Saunter. Use when a project references Saunter, a 1.x or 2.x Bielu.* package, [PublishOperation]/[SubscribeOperation], or the Bielu.AspNetCore.AsyncApi.Attributes.Attributes namespace, or when asked to upgrade these packages.
---

# Migrating to the current Bielu.AspNetCore.AsyncApi

The packages are versioned together: every `Bielu.*` package in a project must be on the same version, so upgrade them all at once. Find the starting point first:

| The project has | Start at |
| --- | --- |
| `Saunter` package, `AddAsyncApiSchemaGeneration`, `MapAsyncApiDocuments` | [Saunter](references/from-saunter.md), then skip straight to the current version |
| `Bielu.*` 1.x, `using Bielu.AspNetCore.AsyncApi.Attributes.Attributes;` | [1.x → 2.0](references/to-2.0.md), then [2.x → 3.0](references/to-3.0.md) |
| `Bielu.*` 2.x | [2.x → 3.0](references/to-3.0.md) |
| `Bielu.*` 3.x | No API was removed within 3.x, but some releases changed behaviour. Read [Changes within 3.x](#changes-within-3x), then update the versions and run the checks below |

Read only the reference files for the hops you need. 3.x is the current major; there is no 4.0 yet. On every hop, also read the [CHANGELOG](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/blob/main/CHANGELOG.md) entries between the installed version and the target, since patch and minor releases can change what the generated documents contain.

## The rule that breaks migrations

Operations are named from the **application's** point of view. Saunter and Bielu 1.x named them from the **client's** point of view, so the names invert:

| Saunter, Bielu 1.x (obsolete in 2.x, removed in 3.0) | Current | Meaning |
| --- | --- | --- |
| `[PublishOperation]` | `[ReceiveOperation]` | Clients publish, the app receives |
| `[SubscribeOperation]` | `[SendOperation]` | Clients subscribe, the app sends |
| `OperationType.Publish` | `OperationType.Receive` | |
| `OperationType.Subscribe` | `OperationType.Send` | |

Never find-and-replace `Publish` with `Send`: that reverses every operation and still compiles. Map each attribute by the table, one at a time.

## Changes within 3.x

No public API was removed within 3.x, but these releases change behaviour an app may depend on. Each change applies when upgrading from an earlier 3.x version, and also when arriving from 2.x or Saunter. The table lists the notable ones; the CHANGELOG is the full record.

| Release | Change | What to do |
| --- | --- | --- |
| 3.6.0 | Arazzo startup validation resolves a `channelPath` into an **AsyncAPI 2.x** source only by a key the served document has: the channel's **address**. The sanitized key that BARAZZO009 recommended before (`ordersidshipped` for `[Channel("orders/{id}/shipped")]`) now fails startup. AsyncAPI 3 sources still resolve by channel id. | Change such steps to the address: `step.Channel("events", "orders/{id}/shipped", ...)`. Then start the app, or run `dotnet arazzo validate`. |
| 3.6.0 | The Wolverine integration reads `[AsyncApiTags]` on message classes, and a document's `AddIncludedTag`/`AddExcludedTag` now decide which Wolverine messages it documents. Before, they applied only to `[AsyncApi]` members. | In a document with tag filters, check that the Wolverine channels you expect are still there. Tag the message classes, or remove the filter. |
| 3.6.1 | Wolverine operation ids no longer change when a document's tag filters leave an operation out: they are the ids the unfiltered document has. A message's routes are now sorted by endpoint URI, and that order decides which route gets the short id. So a message with several routes can get different ids even without a filter. | Re-check any Arazzo `operationId`, client or snapshot that names a Wolverine operation of a message with more than one route, or in a filtered document. |
| 3.6.2 | In an **AsyncAPI 2.x** document, a channel with several operations of one action is written as one `subscribe` (or `publish`) operation, with every message under `message.oneOf`. Before, only the first operation and its message were written. | Expect these channels to change in the diff, and update snapshots or code generated from 2.x documents. |

## Before changing anything

Capture the current document, so the upgrade can be checked against it rather than eyeballed:

1. Run the app and save each `/asyncapi/{name}.json` (or generate them at build time) to a file outside the project, such as `before/v1.json`.
2. Note anything that refers to operations or channels by id: Arazzo workflows (`operationId`, `channelPath`), generated clients, test snapshots. Default operation ids change in 2.0 (see the 2.0 reference), and some 3.x releases change ids and keys too (see [Changes within 3.x](#changes-within-3x)).

## After the upgrade

1. `dotnet build` with no new warnings. `[PublishOperation]`/`[SubscribeOperation]` still compile on 2.x with an `[Obsolete]` warning and are removed in 3.0, so a warning-free 2.x build is the stepping stone.
2. Save the new documents to `after/` and compare:

   ```bash
   dotnet tool install -g Bielu.AspNetCore.AsyncApi.Cli
   dotnet asyncapi diff --base before/v1.json --head after/v1.json --format markdown
   ```

   Expected differences: the `asyncapi` version, operation `action`s that now match the table above, operation ids whose suffix changed, and the 3.x changes listed above. Anything else, such as a missing channel, is a migration bug.
3. Each operation's `action` describes the application: a SignalR hub method clients invoke is `receive`; a message the app pushes or produces is `send`.
4. If the app uses Arazzo, start it, so startup validation runs, and run `dotnet arazzo validate` on its documents. 3.0 validates more strictly, and 3.6.0 resolves 2.x channel paths by address.

Report which hops were done, what the diff showed, and any references to operation ids that were updated or pinned.
