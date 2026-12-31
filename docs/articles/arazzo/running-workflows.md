# Running workflows

`Bielu.AspNetCore.Arazzo.Scalar.Runner` adds a **Run** button to every workflow shown by
[Arazzo in Scalar](scalar.md). It is a package of its own because a run makes real calls: without it, the workflows are
only shown.

## Setup

```sh
dotnet add package Bielu.AspNetCore.Arazzo.Scalar.Runner
```

It brings the version of `Bielu.AspNetCore.Arazzo.Scalar` it needs, which shows the workflows.

```csharp
app.MapScalarArazzoAssets();
app.MapScalarArazzoRunnerAssets();
app.MapScalarApiReference(options => options
    .AddDocument("v1", "Shop")
    .AddArazzoDocument("v1", "Workflows")
    .WithArazzo()
    .WithArazzoRunner());
```

## .NET Aspire

`Bielu.AspNetCore.Arazzo.Scalar.Runner.Aspire` does the same for the Scalar resource of an AppHost, and brings
`Bielu.AspNetCore.Arazzo.Scalar.Aspire` along. The app itself needs neither runner package.

```csharp
builder.AddScalarApiReference()
    .WithArazzo()
    .WithArazzoRunner()
    .WithApiReference(api, options => options
        .AddDocument("v1", "Shop")
        .AddArazzoDocument("v1", "Workflows"));
```

Kafka steps go through the app's broker bridge, which the Scalar container doesn't serve. Give its URL with
`WithArazzoRunnerOptions(runner => runner.BrokerPath = "http://localhost:5000/bielu/scalar/broker")` instead of
`WithArazzoRunner()`, and allow the page with CORS in the app.

HTTP steps go through the container's own proxy, which is on by default. It doesn't send cookies: it passes Scalar's
`X-Scalar-Cookie` header on as it is, so an API that needs a cookie turns the call down, as it does Scalar's own Test Request.
Set `ProxyUrl` to a [Scalar proxy](https://github.com/scalar/scalar/tree/main/projects/proxy-scalar-com) for those.
`IgnoreProxy`, described below, is an option of `WithArazzoRunnerOptions` here too.

## The run dialog

**Run** opens a dialog laid out like Scalar's own Test Request. **Inputs** has a row for each of the workflow's
inputs: untick an optional one to leave it out. An input of `format: uuid` that has no default gets a new UUID for
each run, and inputs that hold objects or arrays are edited as JSON. **Steps** then shows each step as it runs: its
request, its response or message, its success criteria and its outputs. Closing the dialog doesn't stop the run: the button counts
the steps, and the workflow overview colors them.

![A finished run: the inputs as a table on the left; on the right every step with its status and duration, and the workflow outputs](../../images/arazzo/scalar-run-workflow.jpg)

## HTTP, Kafka and SignalR steps

- **HTTP steps** are called from the reader's browser, so another origin has to allow the page with CORS. With Scalar's
  [`proxyUrl`](https://scalar.com/products/api-references/configuration) set (`WithProxy`), they go through that proxy instead,
  under the same conditions as Scalar's own Test Request: a proxy on another host isn't used for a local server. The steps show
  the URL of the API, not the proxy's. The proxy receives everything a step sends, its credentials included. If yours is only
  meant for Test Request, use `WithArazzoRunnerOptions(runner => runner.IgnoreProxy = true)` instead of `WithArazzoRunner()`
  (`ignoreProxy` in the npm package): the steps then call the APIs directly, and only Scalar's Authentication section uses the
  proxy. When Scalar's proxy answers that it couldn't reach the API, the step fails, and its success criteria aren't checked.
  An error page of another proxy can't be told from the API's own answer.
- **Cookies** (`in: cookie` parameters, and API keys in a cookie) are only sent through that proxy, as a page can't set them.
  Without it, a step with a cookie parameter fails, and one with an API key in a cookie says that it is missing. Cookies the
  browser itself has for the page's own origin are sent either way. A `;` or a character outside ASCII in a cookie makes the step
  fail: encode it the way the API expects. The run details hide the cookies and API keys a step sends, also where an output or an answer
  repeats their values; one shorter than four characters is hidden where it stands by itself, not inside another word.
- **Kafka steps** publish and wait for messages through the
  [broker bridge](../scalar-consoles.md#broker-console-kafka), so they need `MapScalarBrokerAssets()` and a
  driver. A channel is reached over the bridge connection with the name and the protocol of its AsyncAPI server; one that
  names no server is on all of the document's. The bridge gets the credentials the server of that connection asks for in the
  AsyncAPI document, not those of another server. It is asked for its connections before that is known: when the
  channel's servers have different credentials, with those selected in the Authentication section, or without any. A bridge
  that refuses that needs a selection, or a channel that names one server. A step whose channel matches no connection, or more than one, fails and publishes
  nothing. Only when the document has no servers at all is the bridge's one connection used, whatever its name.
- **Receiving:** the bridge must read from the start of a topic, or a step can miss a message published just before it:
  set `AutoOffsetReset.Earliest` in `ConfigureConsumer`. A run waits up to 5 seconds for the bridge before its first step.
  After that, a channel that isn't open yet only holds up the step that receives from it.
- **Channel addresses with parameters** (`orders.{orderId}`) are filled in from the step's parameters of the same names, with
  `in: path` or no `in`. One the step doesn't give is taken from where its `location` points in the message a step sends, or
  is its `default`; a step whose address still lacks one fails. A channel is listened to as soon as its address is known, so
  one that takes the output of an earlier step only gets the messages before that with `AutoOffsetReset.Earliest`.
  `AllowChannels` takes whole names, so list every address or leave it out.
- **SignalR steps** connect to the hub from the reader's browser, without the bridge: a channel with a SignalR binding, or on a
  server with the protocol `signalr`. A hub on another origin has to allow the page with CORS, credentials included. All steps of
  a run share one connection, opened before the first step, so a step that joins a group or subscribes counts for the steps
  after it. When the connection drops, the steps waiting on it fail: the hub has forgotten the subscriptions.
  - **Sending** calls the operation's hub method with the payload as its one argument, and fails when the method throws. A
    step that names the channel works too when clients can call only one method on it. For a method that takes JSON as text, as Wolverine's hub
    does, write the payload as text with the content type `text/plain`. Methods that answer with a stream can't be called, and a
    method's return value isn't shown.
  - **Receiving** takes the next message of any method the hub calls on its clients, or of the operation's when the step
    names one. JSON sent as text is read as JSON. Hubs send all kinds of messages, so give the step a `correlationId`.
  - **Credentials** are those the hub's own server asks for in the AsyncAPI document, so it has to declare its security; a
    server that declares none is sent none. A bearer token is sent the way SignalR does;
    an API key goes into the URL, as browsers send no headers with a WebSocket. Basic authentication isn't possible: when the server takes something
    else as well, that is used or asked for.

## Messages between others

A step whose message the reader neither sends nor receives, such as an event one service publishes for another, can be
[observed](extensions-observe.md): the run waits until it sees the message.

## Signing in

The page gets Scalar's own Authentication section, once for every source that declares
security, and uses what is entered there, or on the source's own page, for all workflows. OAuth 2 and
OpenID Connect work too: register the Scalar page as a redirect URL at the provider. What you enter on
the workflows page is lost on reload. The dialog shows the same section when a step needs credentials that the
workflow doesn't get itself, as from a sign-in step: a step gets them itself when its parameters set the token, the cookie or
the API key the operation asks for.

**Run** asks for what is still missing before the first call:

- **Single sign-on** (an OAuth 2 scheme with the authorization code or implicit flow, or OpenID Connect): the provider's
  window opens, and the workflow runs once the reader has signed in. This needs the scheme to be the selected one, and a client
  ID: set both in Scalar's configuration (`AddPreferredSecuritySchemes`, `AddAuthorizationCodeFlow`) so that nobody has to
  enter them. Sources of the same client at the same provider are signed in to once, if they
  need the same scopes.
- **Anything typed in** (a user name and password, a token, an API key): a prompt shows Scalar's fields, and runs the
  workflow from there. Another scheme can be selected in it as well. It is also what opens when single sign-on fails, or the
  browser blocks the window.

A token that says it has expired, as a JWT does, counts as missing: a call is sent something else that was entered for it, or
nothing if it may go without. For a workflow about calls that aren't authorized, choose
**Run without signing in**; that isn't asked again until the page is reloaded or another document is shown.

![The prompt that opens when a workflow is run without credentials, with Scalar's fields for a user name and password](../../images/arazzo/scalar-run-workflow-sign-in.jpg)

![The dialog of a workflow that needs credentials, with Scalar's Authentication section above the inputs](../../images/arazzo/scalar-run-workflow-authentication.jpg)

## Workflows that depend on others

The workflows in a workflow's `dependsOn` run first, in the order they are listed. One that already succeeded in the same run,
also as a step of the workflow that invokes it, is not run again; one that failed is, from its first step, when a `retry`
starts the workflow that needs it again. Their inputs and outputs are read as `$workflows.<id>.inputs` and
`$workflows.<id>.outputs`, or `$sourceDescriptions.<name>.<id>.outputs` for a workflow of another document: the plain id is
this document's own when both have it. If one fails, the workflow that depends on it isn't started; if one
isn't found, or they depend on each other, it fails before any of them makes a call.

Nobody passes inputs to a workflow that runs first, so it gets their defaults. When a required one has no default, the run
asks for them before that workflow starts. An input of the same name in the workflow that depends on it is not used, as it
may mean something else: declare the shared step as a `workflowId` step to pass inputs on.

## Asking the reader during a run

A workflow can stop after a step and ask for a decision, such as approving a case once its details have arrived. See
[Asking the reader](extensions-ask.md).

## XML

Success criteria, selectors and payload replacements of type `xpath` read XML that is text: a response, a message or a payload.
They are evaluated as XPath 3.1, Arazzo's default, also when a document names an older version. A prefix stands for the
namespace the XML itself declares for it. As in any XPath, a name without one means no namespace, so in XML with a default
namespace write `*:order`. A replacement sets the text of the elements or attributes it selects.

## Limits

When a `retry` action names a step or workflow to run first and that fails or isn't found, the run fails without trying the
step again. It doesn't try again either when the named step now chooses another action than before: the run follows that one.

## Example

The [`ArazzoRunner` example](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/src/examples/ArazzoRunner)
signs in, opens a page, waits for the Kafka messages that follow and gets the finished report. Three more of its
workflows [ask the reader](extensions-ask.md): to approve or reject a case once its details have arrived over Kafka, to pick one of three
priorities, which the next HTTP call sends, and to pick one of three resolutions after the details have arrived. It needs a
broker on `localhost:9092`: `docker run -p 127.0.0.1:9092:9092 apache/kafka`.
