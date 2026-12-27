# Arazzo in Scalar

`Bielu.AspNetCore.Arazzo.Scalar` renders Arazzo documents in the [Scalar](https://scalar.com/) API
Reference, on the same page as the OpenAPI and AsyncAPI documents their steps call.

![An Arazzo workflow in Scalar: the source descriptions with their specs, the workflow's inputs and first step, and the workflow overview flowchart with a marker per spec and an end node per end action](../../images/arazzo/scalar-workflow-overview.jpg)

> [!IMPORTANT]
> The plugin uses Scalar's plugin `documentTypes` API, first released in `@scalar/api-reference` 1.80.0
> ([scalar/scalar#10816](https://github.com/scalar/scalar/pull/10816)). `Scalar.AspNetCore` bundles that version from
> 3.0.1 on, and this package depends on it. Older Scalar versions ignore the plugin and show an Arazzo source as an
> empty OpenAPI document.

## Setup

```sh
dotnet add package Bielu.AspNetCore.Arazzo.Scalar
```

```csharp
builder.Services.AddArazzo(options =>
{
    options.WithInfo("Order workflows", "1.0.0");
    options.AddOpenApiSource("orders", "v1");
    options.AddAsyncApiSource("events", "v1");
    options.AddWorkflow("placeOrder", workflow => workflow
        .Step("create", step => step.Operation("createOrder"))
        .Step("announce", step => step.Channel("events", "orderPlaced", ArazzoStepAction.Send)));
});

var app = builder.Build();

app.MapOpenApi();
app.MapAsyncApi();
app.MapArazzo();
app.MapScalarArazzoAssets();

app.MapScalarApiReference(options => options
    .AddDocument("v1", "Orders")
    .AddAsyncApiDocument("v1", "Events")
    .AddArazzoDocument("v1", "Workflows")
    .WithArazzo());
```

`AddArazzoDocument` adds the document `MapArazzo()` serves (`/arazzo/{documentName}.json` by
default) as a Scalar source. `WithArazzo` adds the plugin script, which `MapScalarArazzoAssets`
serves from `/bielu/scalar/arazzo/plugin.js`.

### Options

`WithArazzoOptions` enables the view like `WithArazzo`, with options:

```csharp
app.MapScalarApiReference(options => options
    .AddArazzoDocument("v1", "Workflows")
    .WithArazzoOptions(arazzo =>
    {
        arazzo.EndLabelExtension = "x-page";   // name end nodes after this extension of the end action
        arazzo.AssetsPath = "/bielu/scalar/arazzo";
    }));
```

| Option | Default | Effect |
| --- | --- | --- |
| `EndLabelExtension` | none | A specification extension (`x-…`) on `end` failure actions whose value names the end node they lead to in the workflow overview, in place of the action's name. Actions without it keep their name. |
| `PagesExtension` | none | [Pages view](#pages-view): a document-level extension holding the map of pages. |
| `PageExtension` | none | Pages view: the extension naming the page of a step (the user is on it) or of an action (they land on it). May be the same key as `EndLabelExtension`. |
| `LabelExtension` | none | Pages view: the extension holding a plain-language label on workflows, steps and actions. |
| `ActorExtension` | none | [Sequence view](#actors): the extension on a step or a workflow naming who makes the step's call, in place of the client. |
| `ActorsExtension` | none | Sequence view: a document-level extension holding the actor registry (lane titles, their order, and which actor is the client). |
| `AssetsPath` | `/bielu/scalar/arazzo` | Where `MapScalarArazzoAssets` serves the script. |

The options are written to the page as `window.__BIELU_SCALAR_ARAZZO__`, which the plugin reads when it
starts. With the npm package, pass them to `createArazzoPlugin({ endLabelExtension: 'x-page' })`; with
Scalar's `pluginUrls`, put them on the module URL (`scalar-plugin.mjs?endLabelExtension=x-page`). Every
option except `AssetsPath` names a specification extension and must start with `x-`.

## What is rendered

Step targets emphasize the HTTP method and path or channel action and address. Source versions remain
in the Sources table and target tooltips; steps use compact spec labels. Message payload properties
share the page surface, and nested properties, examples and extensions use consistent disclosure controls.

An AsyncAPI step shows the message it receives, with its payload, next to the step's correlation ID,
timeout, criteria and outputs:

![A step receiving the paymentCompleted message: spec badge, channel link, the message payload's properties, a JSONPath success criterion and a failure branch](../../images/arazzo/scalar-asyncapi-step.jpg)

With its steps collapsed, a workflow reads as an outline of what each step calls:

![The placeOrder workflow with its five steps collapsed, each showing its spec and target in one line, beside the workflow overview](../../images/arazzo/scalar-collapsed-steps.jpg)

The trackOrder workflow's overview, expanded to fill the window, with its `place` step expanded to show the
placeOrder workflow it invokes; the `cancelled` action's `goto` to placeOrder is a workflow node of its own:

![The trackOrder overview with the place step expanded: placeOrder's steps in a box of their own with their end nodes rejected, declined and Success, next to trackOrder's status step and its retry, goto placeOrder and Failed branches](../../images/arazzo/scalar-expanded-workflow.jpg)

- The document's `info`, its `$self` URL (Arazzo 1.1) and its `sourceDescriptions`. Each source shows its spec and version, whether
  it is loaded in the page, and how many steps use it, and the header counts the steps per spec.
- A filter box under the header that narrows the workflows and steps by id, summary, description,
  target or action (every word must match), keeping each step's number. With the [Pages view](#pages-view)
  configured, it also finds the labels, page titles and routes it shows: a step's own, and those of the
  actions it runs. Scalar's own search (Ctrl+K)
  does not index plugin documents yet.
- One sidebar entry per workflow, with one child entry per step. Sidebar clicks, deep links and
  scroll position stay in sync, as they do for operations.
- For each workflow: its inputs (nested properties fold out, with an **Example input** to copy: a JSON object
  made from the inputs schema, taking its `example`, `examples`, `const`, `default` or `enum` where it
  has one, a sample for known string formats such as `uuid` and `date-time`, and the number for a .NET
  number also read from a string), shared parameters, steps, success
  and failure actions, and outputs.
- A workflow overview beside the steps (above them when the view is narrower than 960px): a flowchart of the steps, with arrows for `dependsOn` (or
  document order) and labeled success and failure branches for `onSuccess`/`onFailure`: each branch
  shows its criteria, and an action without criteria (the catch-all) reads "otherwise"; hovering a
  branch's label shows the action's name. Drag to pan,
  scroll to zoom, click a step to jump to it, or expand it to fill the window. It follows Scalar's
  light and dark themes. From the keyboard, the focused overview pans with the arrow keys, zooms with
  `+`/`-` and resets with `0`; Tab reaches each step box, and Enter opens the step: its section unfolds,
  scrolls into view and takes keyboard focus. A step inside an expanded workflow opens in that workflow's
  own section, and a step the filter hides is shown until the filter changes. Each step box has a
  colored marker for the spec its target is described in, explained by a legend in the corner.
  - **Actions.** A step's branches are the actions Arazzo runs for it: its own `onSuccess`/`onFailure`
    plus the workflow's `successActions`/`failureActions`, which apply to every step. A step that declares
    an action with the same name overrides the workflow's for that step only. A success action without
    criteria always applies, so no arrow continues to the next step in document order after it.
  - **Order.** The boxes under a step are always in the same order: its failure paths on the left, in the
    order of its `onFailure` actions (so a `retry` through a workflow and the end nodes appear as written),
    then the steps it continues to (`dependsOn`, document order, or a `goto`), and Success on the right. The
    same rule holds inside an expanded workflow, and expanding or collapsing one never reorders the boxes
    beside it.
  - **Ends.** `end` success actions lead to one Success node, and so does the last step (or a step no
    other step depends on) unless one of its success actions always applies (has no criteria), since Arazzo ends a workflow
    successfully after its last step; that arrow is labeled with the step's success criteria when they
    are short. `end` failure actions lead to one Failed node while they can't be told apart; when they
    have different names, each gets its own end node named after the action, or after the value of the
    extension set with [`EndLabelExtension`](#options). An end node is drawn once per step that leads to it,
    right under that step, so steps side by side that share Success and Failed don't cross each other's
    arrows.
  - **Retries.** A `retry` through another step gets an arrow to that step and one back, since the
    retrying step runs again afterwards. A `retry` of the step itself (no `stepId` or `workflowId`) is a
    `↻` badge on the step's box with its limit and delay (`↻ ≤ 3× 2s`); hovering the box lists its
    criteria.
  - **Workflows.** A workflow that a step invokes (`workflowId`), or that a `goto`/`retry` action invokes,
    is a node of its own, drawn with a thick outline and listed in the legend. Actions invoking the same
    workflow share one node. A `retry` through a workflow gets an arrow to the workflow node, labeled with
    its criteria and limit (`$statusCode == 401 — retry, ≤ 1×`), and an arrow back to the step, which runs
    again afterwards; a `goto` gets only the arrow there. When the retried workflow is expanded, the arrow
    back starts at its own Success node, where control returns to the step.
  - **Expanding workflows.** A workflow node whose workflow is found has a `+` button (Tab reaches it, Enter
    or Space presses it): it shows that workflow's steps inside the diagram, in a box of their own entered
    from the workflow node, with their own arrows and ends. Workflows inside it expand the same way. A
    workflow that is already expanded further up the path is not expanded again: it is marked `↻` (a cycle).
    `−` hides the steps again, along with anything expanded inside them. The workflow's steps open below its
    node, which stays where it was under the pointer; the zoom is kept (the overview is scaled to fit only
    when it is shown, reset or resized), and the full-window view stays open. While a workflow is expanded,
    the overview beside the steps may grow to the height of the window, and pans beyond that.
  - **What each step does.** A step's box has a second line: `POST /orders` for an OpenAPI step, and for an
    AsyncAPI step whether it publishes or waits for a message, on which channel, and for how long
    (`→ sends orderPlaced`, `← receives paymentCompleted · 1 min`). Its tooltip says it in a sentence,
    with the correlation a receiving step waits for ("the one matching orderId from create").
  - **Full window.** The expand button opens the overview over almost the whole window. A graph that fits
    at a readable size is scaled to fit; a taller one (a workflow with another expanded inside it) is drawn
    a little larger than its natural size from the top, and the reader pans down, rather than shrinking it
    until its text can't be read.
  - **Data flow.** The tabs under the overview's title (**Technical**, **Data flow**, **Sequence**, and **Pages**
    when the document describes its pages; in the full-window view they share a bar with the legend; the Left
    and Right arrow keys move between them) switch it
    from the order steps run in to the values passed between them: the workflow's
    inputs, each step, other workflows whose outputs a step reads, and the workflow's outputs, with an arrow
    from where each value comes from to everything that reads it, named on the arrow ("orderId body, total body"). A
    value read through a JSON Pointer is named with it (`bank#/id`), and each value is followed by a tag, in its own
    colour, saying where on the call or message it comes from: `body` or `header` of an HTTP response, `HTTP` for
    `$statusCode`, `$url`, `$method` and `$request.*`, `payload` of a message, a message header named by the
    protocol of its channel's servers (`kafka header`, `sqs header`, or `message header` when the protocol isn't
    known), or `input`. The legend lists the tags in use, and each value's details say the same in words. It
    is built from the Runtime Expressions the steps hold (`$inputs`, `$steps.<id>.outputs`,
    `$workflows.<id>.outputs`, including a receiving step's `correlationId`). A step that passes nothing is
    still drawn. Workflow-level parameters, which every step receives, are left out. The choice is
    remembered in the browser, as the Pages view is.

    ![The placeOrder workflow in the Data flow view: inputs to create, create's orderId and total to the steps that read them and to the workflow's outputs](../../images/arazzo/scalar-data-flow.jpg)

    Each arrow's label opens what flows along it (by pointer, Enter or Space): for every value, the expression it is
    set from (`$response.body#/id`, or a Selector Object's context and JSONPath) and what that is (the `201`
    response body of `POST /orders`, a message payload, the workflow's inputs), where the receiving step or the
    workflow's outputs use it (`request body /orderId`, `correlation`), its schema as the loaded OpenAPI or
    AsyncAPI document describes it, and a link to where that schema is defined: the named schema's page in
    Scalar (**Schema Order**), else the operation or channel, or the input's row.

    ![What flows from create to requestPayment: orderId and total, each set from the 201 response body of POST /orders, with its schema and a link to the Order schema](../../images/arazzo/scalar-data-flow-values.jpg)

  - **Sequence.** The **Sequence** view draws who the workflow talks to, in the order its steps run (by
    `dependsOn` when the workflow uses it): a lane for the client running it, one per source description it
    talks to (named after the source, with its spec and document title), and one per workflow it calls that isn't drawn as a stage. An
    OpenAPI step is a request (`POST /orders`) and the response its success criteria expect (`201`, dashed);
    an AsyncAPI step publishes to, or is delivered from, its source's lane, noting how long it waits and what
    it's matched on. A step that invokes a workflow is a stage: that workflow's own messages, drawn in place on a
    band numbered in run order and titled with its summary, so a workflow composed of others reads as its stages
    (one level deep; a workflow that isn't loaded is a call into its lane). A step that can end
    more than one way is framed in a UML `alt` fragment: the success path first (`[201]` and its response),
    then each conditional success action and each failure action under its condition (`[400]`, `[if …]`,
    `[otherwise]`), with the response or message it ends on and where it leads ("rejected: end", "retry after
    2 s × 3"). The request is drawn once, above the `alt`, since every way starts with it. A stage's
    own `alt` comes right after its band, on the invoking step's lane as the workflow returning to it, so its
    actions read the same whether or not the invoked workflow is loaded. Each step's name on the
    left opens the step.

    Steps that run at the same time are framed in a UML `par` fragment, a dashed line between each step's
    messages: consecutive steps, in a workflow that uses `dependsOn`, none of which waits on another (by
    `dependsOn` or by reading its outputs). Two stages can be branches of one `par`, and a stage's own steps
    can run at the same time inside its band.

    <a id="actors"></a>**Actors.** Arazzo has no field for who makes a step's call, since the workflow's runner
    makes them all, so every arrow starts at the client. To draw calls services make to each other (the orders
    service asking the payment gateway to authorize a payment), set `ActorExtension` (such as `x-actor`) and
    name the caller on the step, or on its workflow for all of its steps. A source description's name puts the
    call on that source's lane; any other name gets a lane of its own. The step's request, message or workflow
    call then starts from that lane, and its response or delivered message goes back to it. A stage's steps take
    the actor of the step invoking their workflow unless they, or their workflow, name one. The client's lane is
    left out when no step is the client's. The extension only changes the drawing: a runner still makes every
    call itself.

    With `ActorsExtension` (such as `x-actors`), the document can also hold an actor registry: actor name →
    `{ "title", "description", "client" }`. A lane it lists (a source description's lane by the source's name)
    is titled after it, with the description in its tooltip, and comes first, in the registry's order. The entry
    with `"client": true` names the client: its title replaces "Client", and the steps without an actor, or
    naming it, are on its lane.

    ```json
    "x-actors": {
      "storefront": { "title": "Storefront", "client": true },
      "orders": { "title": "Orders service" },
      "payments": { "title": "Payment gateway", "description": "Authorizes and captures card payments." }
    }
    ```

    ![The placeOrder workflow in the Sequence view: Client, orders and events lanes, the POST /orders request and its 201, the messages sent and received with their timeouts and correlation](../../images/arazzo/scalar-sequence.jpg)

  - **Export.** The download button beside the overview's expand button (inline and full window) saves the
    overview as it is shown, with its expanded workflows and in the current light or dark theme, as an SVG
    (styles written onto each element, so it looks the same outside Scalar) or a PNG at twice its size. **Copy
    as Mermaid** copies a Mermaid `flowchart TD` with the same boxes, labelled arrows (failure paths dashed)
    and an expanded workflow as a `subgraph`, for Markdown that renders Mermaid (GitHub, GitLab, many
    wikis); without clipboard access it downloads a `.mmd` file instead.
  - **Workflows of other documents.** A call such as `$sourceDescriptions.identity.signIn` expands too when
    the Arazzo document that source names is loaded on the same Scalar page, for example a second Arazzo
    source published by the service that owns the workflow. A qualified call always goes to that document,
    even when this one has a workflow with the same id. Its steps resolve in their own document: its
    reusable actions, its page registry in the Pages view, and its step targets. The cycle check counts the
    document as well as the workflow, so a call back into this document is marked `↻`. The group is labelled
    with the readable form, `identity.signIn`, and so is the node when the document isn't loaded, in which
    case it can't be expanded. Boxes inside it have no step section on this page, so they don't open one. The document may load after this one: the view keeps checking until every source, and every Arazzo source of the
    documents those lead to, is loaded. A relative source URL resolves against the document's `` when it has one,
    as Arazzo specifies, else against the URL it was loaded from. The step badge shows the called document's Arazzo
    version, and the step counts under that source in Sources.
- For each step: the operation, channel or workflow it targets, with that target's description and
  its own parameters. A step that invokes a workflow has a "Show its steps" button that lists that
  workflow's steps (each with what it calls) under the target, read-only and one level deep. This includes a
  workflow of another loaded Arazzo document. The target link goes to the workflow itself, in its own
  document when it is another one. An AsyncAPI step also shows the message it sends or receives: its payload as
  a property list (references followed into the AsyncAPI document), its content type, and its first
  example payload; a payload in another schema format, such as Avro, is shown as written. An OpenAPI step
  shows what its operation accepts and returns: the request body schema (in the media type the step sends,
  with the others named), and each response by status, its schema, example and headers folding out. A
  response the step's success criteria check for (`$statusCode == 201`) is marked "Success criteria", and
  one an action's criteria check is marked with the action's name; a `4XX` range counts only for codes the
  operation doesn't declare on their own. Swagger 2.0 body parameters and response schemas are read too. Then come
  the step's parameters, request body, success criteria,
  `onSuccess`/`onFailure` actions and outputs. Arazzo 1.1 steps also show their `timeout` and
  `correlationId`. A criterion that isn't a simple condition is labeled with its language
  (`regex`, `jsonpath`, `xpath`, plus the version when given) and the context it reads, and an
  action that starts a workflow lists the `parameters` it passes. A request body lists its
  `replacements` (target, its selector type, and the value written there). Wherever a value can be
  an Arazzo 1.1 Selector Object (outputs, parameters, replacements), it reads as
  "`$.lines[0]` on `$response.body`" with its language as a badge, rather than as raw JSON. Reusable objects (`$components.parameters.*` and the
  like) are resolved, and a parameter that came from one says which (`from $components.parameters.tenant`).
- Runtime Expressions link to what they read, wherever they appear: in parameters, request bodies,
  replacements, criteria, actions, outputs and `correlationId`. `$inputs.<name>` goes to the workflow's
  input, `$steps.<id>.outputs.<name>` to that step's output (opening the step first),
  `$workflows.<id>.outputs.<name>` to that workflow's output, and `$components.<kind>.<name>` to the
  component. The row it lands on is highlighted for a moment. An expression that names an input,
  step, output, workflow, component or source description the document doesn't declare is underlined
  in red, with the reason in its tooltip. Each output lists the steps that read it ("Used by
  requestPayment, workflow outputs"), and a workflow output lists the steps of other workflows that do.

  ![The createOrder step: its replacements link to the workflow inputs they read, and each output lists the steps that read it](../../images/arazzo/scalar-expression-links.jpg)

  ![The createOrder step: the operation's request body schema, its 201 response marked as the success criteria with its schema, and its 400 response marked with the rejected action](../../images/arazzo/scalar-operation-exchange.jpg)

- Each step target is labeled with its spec: `OpenAPI`, `AsyncAPI` or `Workflow`, with the version in its tooltip and the Sources table. Channel
  steps also say whether they send or receive. See [Which spec a step targets](#which-spec-a-step-targets).
- The reusable `components` (input schemas, parameters, success and failure actions) in a section
  of their own after the workflows, with a sidebar entry.
- Specification Extensions (`x-*` fields) on the document, `info`, source descriptions, workflows,
  steps, request bodies, actions and components, in a collapsed "Extensions" list. Scalar's own
  `x-scalar-*` fields are left out.
- Steps start collapsed, each showing a one-line summary of what it targets (spec, action and target),
  so a long workflow reads as a list. The chevron beside a heading opens one step, a workflow's
  "Expand steps" button opens all of them (and "Collapse steps" folds them again), and clicking a step in
  the overview opens it. A page opened on a step's own link starts with that step open.
- Problems the view can find on its own are listed under the header ("1 error · 3 warnings found in this
  document"), each linking to its step; listed again at the top of the step, counted beside its heading, and
  marked on its box in the overview. Errors are certainly wrong: a target the loaded sources don't declare, a
  source description, workflow or step that doesn't exist (in a target, `goto`, `dependsOn` or Runtime
  Expression), a required path parameter that isn't passed, or a duplicate `stepId`. Warnings are likely
  mistakes: a parameter the operation doesn't declare (headers aren't checked), a required query parameter
  that isn't passed, a status the criteria check that the operation doesn't return, a step that depends on
  one whose success always ends the workflow (so it never runs), and an expression that reads a step that
  doesn't run first, or a step that sends its own output. A target is only checked once the documents it
  could be in are loaded. The `ArazzoValidator` in .NET and the `BARAZZO` analyzers check the document
  itself; these checks add what only the loaded OpenAPI and AsyncAPI documents can tell.

  ![The field reference with three warnings in the header, one listed at the top of the create step, and markers on the step boxes in the overview](../../images/arazzo/scalar-diagnostics.jpg)

- Each workflow and step heading has a copy-link button. With Scalar's `classic` layout, each
  workflow can be collapsed.

A step's target is looked up in the documents loaded in the same Scalar page. The step's
source description URL is matched against the URL each Scalar source was loaded from, so a
generated `/openapi/v1.json` source description finds the `/openapi/v1.json` Scalar source. When
the target's document is not loaded, the step still shows the raw `operationId` or path.

A resolved target is a link. It names the target (its `operationId`, or the AsyncAPI operation or
channel name) rather than the raw `{$sourceDescriptions.…}` reference, and opens it in its own
document: the OpenAPI operation, the AsyncAPI operation, or the channel. Scalar picks the document it
shows when the page loads, so following the link reloads the page at the target's deep link. Back
and Forward switch documents the same way, and Ctrl-click opens the target in a new tab. A step that
invokes another workflow links to that workflow's section. The links use the ids of Scalar's own
sidebar, so they follow any `generateOperationSlug` the page sets; they assume Scalar's default hash
routing.

The [`ArazzoScalar` example](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/src/examples/ArazzoScalar)
puts this together: two workflows mixing HTTP operations and messages, rendered at `/scalar`. They
are built with the fluent API, including payload replacements, Selector Object parameters and
outputs, workflow outputs a later workflow reads, and a reusable failure action. The example also
serves a hand-written "Arazzo field reference" document (`wwwroot/fixtures`) that uses every field of
Arazzo 1.1, so the view is checked against fields the example's workflows don't use. For what the
builders can and cannot produce, see [Authoring coverage](overview.md#authoring-coverage).

## Pages view

For readers who think in screens rather than operations, the workflow overview can show the pages a user
goes through. Describe the app's pages once on the document, then say which page each step is on and which
page each action lands on, with plain-language labels:

```json
{
  "arazzo": "1.1.0",
  "x-shop-pages": {
    "checkout": { "title": "Checkout", "route": "/checkout" },
    "payment": { "title": "Payment", "route": "/checkout/payment", "description": "Card details." },
    "paymentDeclined": { "title": "Payment declined", "route": "/checkout/declined" }
  },
  "workflows": [{
    "workflowId": "placeOrder",
    "x-label": "Place an order",
    "steps": [
      { "stepId": "create", "operationId": "createOrder", "x-page": "checkout", "x-label": "Place the order" },
      {
        "stepId": "paymentCompleted", "channelPath": "…", "x-page": "payment", "x-label": "Wait for the payment",
        "onFailure": [{ "name": "declined", "type": "end", "x-page": "paymentDeclined", "x-label": "Card declined" }]
      }
    ]
  }]
}
```

```csharp
app.MapScalarApiReference(options => options
    .AddArazzoDocument("v1", "Workflows")
    .WithArazzoOptions(arazzo =>
    {
        arazzo.PagesExtension = "x-shop-pages";
        arazzo.PageExtension = "x-page";
        arazzo.LabelExtension = "x-label";
    }));
```

With the fluent API, add them with `WithExtension` on the options, workflows and steps, and through an
action's `Extensions`; the [`ArazzoScalar` example](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/src/examples/ArazzoScalar)
does. When any of the three options is set and the document uses it, the overview (inline and full window)
gets a **Pages** tab beside Technical, Data flow and Sequence. Technical, the view described above, is the default; the choice applies
to every workflow on the page and is remembered in the browser.

![The trackOrder overview in the Pages view, with placeOrder expanded: steps in labelled page bands (Checkout, Payment, Order confirmed, Order status), plain-language labels, and failure ends named after the page they show](../../images/arazzo/scalar-pages-view.png)

In the Pages view:

- Steps are grouped into bands, one per page, titled with the page's title and route ("Payment ·
  /checkout/payment"). Consecutive steps on the same page share a band; steps without a page are in a muted
  "No page" band. A band never covers boxes that aren't its steps: when other boxes sit between them, each
  step gets a band of its own. An expanded workflow's steps get their own bands inside its box. A band is
  centered on its steps and as wide as its title, and the layout keeps that room free, so a long route over a
  short step stays inside its workflow's box and clear of the branch beside it. A title and route longer
  than 64 characters are cut with "…"; the band's tooltip has them in full.
- Boxes show the step's label, or its `stepId` when it has none; the `stepId` is in the tooltip. A workflow
  node shows the label (or the summary) of the workflow it calls.
- Arrows show the action's label, or its criteria (or "otherwise") when it has none. The arrow on to the
  next step after a step succeeds has no label (the Technical view shows its success criteria there), and
  the arrow to Success after the last step reads "done".
- A page's title is drawn over the arrows that cross it, so an arrow into a page's first step passes behind
  the title rather than through its text.
- An end node is named after the page its actions land on (from `PageExtension`, or `EndLabelExtension`),
  with their label under it, when every arrow into it lands on that page; Success then shows that page
  with a ✓. When the arrows into one end node land on different pages (paid orders on Confirmation,
  pending ones on Review, or two steps' `rejected` actions on pages of their own), or one of them has no
  page (the "done" arrow after the last step), the end node keeps its generic name and each arrow ends with
  its own page ("→ Confirmation"). Since an end node is drawn once per step, a copy reached by a single
  arrow is named after that arrow's page instead.
- Everything else is as in the Technical view: the same order, colors and arrows, and expanding and
  collapsing keeps the zoom and the node under the pointer. Switching views keeps the zoom too. The legend
  explains the bands and end pages.
- Whether the Pages tab appears counts the actions every step runs, so a page on a workflow-level
  `successActions`/`failureActions` entry is enough.
- The step list shows each step's page and label above its heading.

## Which spec a step targets

An Arazzo workflow can mix HTTP calls (OpenAPI) and messages (AsyncAPI), so each step says which
one it targets. The spec is worked out in this order:

1. When the target is found in a loaded document, that document's `openapi`, `swagger` or
   `asyncapi` field gives the spec and its version.
2. Otherwise the step's source description decides: the one named by
   `{$sourceDescriptions.NAME.url}#/…` or by a qualified `$sourceDescriptions.NAME.operationId`, through
   its `type`. A source without a `type` falls back to the pointer: `/paths/…` is OpenAPI, and
   `/channels/…` and `/operations/…` are AsyncAPI. A `channelPath` step is always AsyncAPI.
3. A bare `operationId` that is not loaded takes the spec all the source descriptions share. When
   they mix specs, no badge is shown.

In cases 2 and 3 the badge has a dashed border and reads "not loaded". A step that invokes another
workflow is labeled `Workflow`. The generated `sourceDescriptions` from `AddOpenApiSource` and
`AddAsyncApiSource` always set `type`, so this fallback works for them.

The spec is also shown as a color (blue for OpenAPI, purple for AsyncAPI, gray for workflows),
taken from Scalar's theme, but the badge text and the diagram's legend and tooltips always name it,
so the color is never the only cue.

## Running workflows

`Bielu.AspNetCore.Arazzo.Scalar.Runner` adds a **Run** button to every workflow. It is a package of its own
because a run makes real calls: without it, the workflows are only shown.

```sh
dotnet add package Bielu.AspNetCore.Arazzo.Scalar.Runner
```

```csharp
app.MapScalarArazzoAssets();
app.MapScalarArazzoRunnerAssets();
app.MapScalarApiReference(options => options
    .AddDocument("v1", "Shop")
    .AddArazzoDocument("v1", "Workflows")
    .WithArazzo()
    .WithArazzoRunner());
```

**Run** opens a dialog laid out like Scalar's own Test Request. **Inputs** has a row for each of the workflow's
inputs: untick an optional one to leave it out. An input of `format: uuid` that has no default gets a new UUID for
each run, and inputs that hold objects or arrays are edited as JSON. **Steps** then shows each step as it runs: its
request, its response or message, its success criteria and its outputs. Closing the dialog doesn't stop the run: the button counts
the steps, and the workflow overview colors them.

![A finished run: the inputs as a table on the left; on the right every step with its status and duration, and the workflow outputs](../../images/arazzo/scalar-run-workflow.jpg)

- **HTTP steps** are called from the reader's browser, so another origin has to allow the page with CORS.
- **Kafka steps** publish and wait for messages through the
  [broker bridge](../scalar-consoles.md#broker-console-kafka), so they need `MapScalarBrokerAssets()` and a
  driver. A channel is reached over the bridge connection with the name of its AsyncAPI server; a step whose
  channel matches none, or more than one, fails and publishes nothing. The bridge must read from the start of a topic, or a step can miss a message published just
  before it: set `AutoOffsetReset.Earliest` in `ConfigureConsumer`.
- **Signing in:** the page gets Scalar's own Authentication section, once for every source that declares
  security, and uses what is entered there, or on the source's own page, for all workflows. OAuth 2 and
  OpenID Connect work too: register the Scalar page as a redirect URL at the provider. What you enter on
  the workflows page is lost on reload. The dialog shows the same section when a step needs credentials that the
  workflow doesn't get itself, as from a sign-in step.

  ![The dialog of a workflow that needs credentials, with Scalar's Authentication section above the inputs](../../images/arazzo/scalar-run-workflow-authentication.jpg)

### Asking the reader during a run

Some workflows need a decision that depends on what happened so far, such as approving a case once its details have
arrived. `Ask` has the runner stop after a step and ask for inputs of the workflow, and `OnAnswer` goes to a step by the
answer:

```csharp
.WithInputs<ReviewCaseInputs>(json)                       // has Decision (approve or reject) and Reason
.Step("detailsAdded", step => step
    .Channel("events", "case.details-added", ArazzoStepAction.Receive)
    .WithCorrelationId("$steps.createCase.outputs.caseId")
    .Output("amount", "$message.payload#/amount")
    .Ask("Pay {$steps.detailsAdded.outputs.amount}?", "decision", "reason")
    .OnAnswer("decision", "approve", "approveCase")
    .OnAnswer("decision", "reject", "rejectCase"))
```

![A run waiting for an answer: the question under its step, a field for the reason, and the buttons Approve and Reject](../../images/arazzo/scalar-run-workflow-question.jpg)

- The names are inputs of the workflow. They are asked for once the step has succeeded instead of before the run, and
  read as `$inputs.decision` like any other, in the step's own success actions too.
- A name the workflow has no input for, or an answer its `enum` doesn't have, fails when the document is built. Inputs
  set with `WithInputsReference` aren't checked.
- The message is what the reader has to know to answer. It is plain text and may hold Runtime Expressions, which can
  read the step's outputs.
- An input with an `enum`, or a boolean, becomes a button per value, and clicking one goes on with the run. With no
  such input, or several, there is a **Continue** button instead. Nothing is chosen beforehand.
- The step's `timeout` doesn't count while the reader thinks. With the dialog closed, the workflow's button says
  **Answer needed**.
- A step that is reached again asks again.

Arazzo has no step for a person, so `Ask` writes an extension, and the document stays valid Arazzo. A runner that
doesn't know the extension takes these inputs before the run. In a document that isn't written with the builder, add it
yourself:

```json
"x-ask": {
  "message": "Pay {$steps.detailsAdded.outputs.amount}?",
  "inputs": ["decision", "reason"]
}
```

Not supported yet: XPath conditions, a workflow's `dependsOn`, channel address parameters, cookie
credentials and Scalar's proxy setting. There is no `.Aspire` package for the runner.

The [`ArazzoRunner` example](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/src/examples/ArazzoRunner)
signs in, opens a page, waits for the Kafka messages that follow and gets the finished report. Three more of its
workflows ask the reader: to approve or reject a case once its details have arrived over Kafka, to pick one of three
priorities, which the next HTTP call sends, and to pick one of three resolutions after the details have arrived. It needs a
broker on `localhost:9092`: `docker run -p 127.0.0.1:9092:9092 apache/kafka`.

## .NET Aspire

`Bielu.AspNetCore.Arazzo.Scalar.Aspire` does the same for the Scalar resource of a .NET Aspire AppHost
(`Scalar.Aspire`), where the API Reference runs in a container rather than in your app:

```sh
dotnet add package Bielu.AspNetCore.Arazzo.Scalar.Aspire
```

```csharp
var api = builder.AddProject<Projects.Orders>("api");

builder.AddScalarApiReference()
    .WithArazzo()
    .WithApiReference(api, options => options
        .AddDocument("v1", "Orders")
        .AddArazzoDocument("v1", "Workflows"));
```

`WithArazzo` registers the plugin through Scalar's `PluginUrls` option, which loads it as an ES module
before the API Reference mounts, so the container keeps its own Scalar bundle. By default the module is
`dist/scalar-plugin.mjs` from jsDelivr, pinned to the `@bielu/scalar-arazzo` version released with the
package; pass `pluginUrl:` to load it from somewhere else. `AddArazzoDocument` adds the document the API
serves with `MapArazzo()` (`/arazzo/{documentName}.json` by default) as a source of that API reference,
next to its OpenAPI and AsyncAPI documents. The app itself doesn't need `Bielu.AspNetCore.Arazzo.Scalar`
for this: the container renders the documents.

To set the [options](#options) (`EndLabelExtension`, the Pages view's `PagesExtension`,
`PageExtension` and `LabelExtension`, and the Sequence view's `ActorExtension` and `ActorsExtension`), call `WithArazzoOptions` instead of `WithArazzo`:

```csharp
builder.AddScalarApiReference()
    .WithArazzoOptions(arazzo =>
    {
        arazzo.PagesExtension = "x-shop-pages";
        arazzo.PageExtension = "x-page";
        arazzo.LabelExtension = "x-label";
    })
    .WithApiReference(api, options => options.AddArazzoDocument("v1", "Workflows"));
```

The module has no other way to receive them, so they go in the query string of its URL
(`scalar-plugin.mjs?pagesExtension=x-shop-pages&…`). `arazzo.PluginUrl` replaces the default URL; its
own query parameters and fragment are kept. With no options set, the URL is the one `WithArazzo` uses.

Every way of setting the options (`WithArazzoOptions` in the app or the AppHost, `createArazzoPlugin`,
the page global and the module URL) accepts the same names: `x-` followed by a name. .NET throws for
anything else, such as `x-` alone or `page`; the JavaScript entry points ignore it.

> [!IMPORTANT]
> The plugin needs `@scalar/api-reference` 1.80.0 or later in the Scalar container image. The package depends on
> Scalar.Aspire 1.0.2 or later, whose image ships 1.81.0; Scalar.Aspire 0.15.0 and earlier ship an older one,
> which shows an Arazzo source as an empty OpenAPI document.

## Without ASP.NET Core

The bundle is also published to npm as `@bielu/scalar-arazzo`. [Arazzo for Scalar](../npm/scalar-arazzo.md)
walks through it from a JavaScript app, with its options and other entry points:

```ts
import { createArazzoPlugin } from '@bielu/scalar-arazzo'

Scalar.createApiReference('#app', {
  sources: [
    { title: 'Pets', url: '/openapi/v1.json' },
    { title: 'Workflows', url: '/arazzo/v1.json' },
  ],
  plugins: [createArazzoPlugin()],
})
```

`dist/scalar-plugin.mjs` can be passed to Scalar's `pluginUrls` instead.

Each Scalar reference keeps its own Arazzo plugin options. Multiple references on the same page can use different extension names. Retry paths show the fallback action reached when the retry limit is exhausted.
