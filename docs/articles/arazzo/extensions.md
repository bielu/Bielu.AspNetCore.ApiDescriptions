# Extensions

Arazzo lets a document carry fields of its own, as long as their names start with `x-`. A tool that doesn't know one ignores
it, so the document stays valid Arazzo. These packages read a few, for what Arazzo has no field for:

| Extension | Goes on | Says | Read by |
| --- | --- | --- | --- |
| [`x-ask`](extensions-ask.md) | a step | what to ask the reader once the step has succeeded | the [runner](running-workflows.md) |
| [`x-observe`](extensions-observe.md) | a step | that others exchange its message | the [runner](running-workflows.md) |
| [`x-actor`](extensions-actors.md) | a step, a workflow | who makes the call | the Sequence view ¹, LikeC4 |
| [`x-actors`](extensions-actors.md#naming-the-actors) | the document | the actors' titles and order, and which one is the client | the Sequence view ¹, LikeC4 |
| [`x-pages`](extensions-pages.md) | the document | the pages of the app | the Pages view ¹ |
| [`x-page`](extensions-pages.md) | a step, an action | the page the user is on, or lands on | the Pages view ¹, end nodes ¹ |
| [`x-label`](extensions-pages.md) | a workflow, a step, an action | a plain-language label | the Pages view ¹ |

¹ Only once you name the extension in the [options of the Scalar view](scalar.md#options). The names are yours to choose; the
ones here are those the docs use.

Only `x-ask` and `x-observe` change what a run does. The others change how the workflow is drawn.

## Your own extensions

Add any other `x-*` field for your own tools. The builders have a method for each place:

| Goes on | Method |
| --- | --- |
| the document | `options.WithExtension(name, value)` |
| a source description | `options.WithSourceDescriptionExtension(sourceName, name, value)` |
| `components` | `options.WithComponentsExtension(name, value)` |
| a workflow | `workflow.WithExtension(name, value)` |
| a step | `step.WithExtension(name, value)` |
| a step's request body | `step.WithRequestBodyExtension(name, value)` |
| a parameter, action, criterion, selector or payload replacement | the `Extensions` of the model object you pass |

```csharp
options.WithExtension("x-owner", "orders-team");
options.AddWorkflow("placeOrder", workflow => workflow
    .WithExtension("x-tier", 1)
    .Step("create", step => step.Operation("createOrder")));
```

A value is any JSON. A name that doesn't start with `x-` throws. Setting the same name again replaces its value.

The [Scalar view](scalar.md) lists the extensions of the document, its `info`, source descriptions, workflows, steps, request
bodies, actions and components under **Extensions**, collapsed.
