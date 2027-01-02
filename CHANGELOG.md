# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and from now on the
`[Unreleased]` section and released version entries are managed with
[changesets](https://github.com/changesets/changesets) — see [`.changeset/README.md`](.changeset/README.md).

This project is a fork/evolution of [Saunter](https://github.com/asyncapi/saunter), the original AsyncAPI documentation generator for .NET. Below you'll find both the version history for Bielu.AspNetCore.AsyncApi and a comparison of changes from the original Saunter library.

> **Versioning note.** Every NuGet package in this repository shares a single version (in
> `version.props`), so they are always released together. The first stable release, `1.0.0`, shipped
> on 2026-08-02; before it, the suite was published only to the **`beta` pre-release channel** on
> NuGet.org (`1.0.0-beta.*`). The [Pre-release channel history](#pre-release-channel-history) below
> reconstructs, from the published packages, when each package and capability first became available
> on that channel.

## [Unreleased]

_Nothing yet._

## [3.9.2] - 2027-01-02

### Patch Changes

- [#538](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/538) [`c5a0b47`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c5a0b471074dff618cb8cccd5735f617c4a067d9) Thanks [@bielu](https://github.com/bielu)! - `Bielu.Arazzo.NET` no longer depends on `JsonPointer.Net`, whose NuGet packages carry an Open Source Maintenance Fee agreement. JSON Pointers in runtime expressions now follow RFC 6901 more closely: `-` no longer resolves to the last element of an array, and a pointer that starts with a second `#` is reported as malformed.

- [#541](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/541) [`d02c401`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/d02c4019ac0a27753e090ff785438cd4a07f9a5a) Thanks [@bielu](https://github.com/bielu)! - Drop direct dependencies that are no longer needed. The Scalar `.Aspire` packages no longer reference `MessagePack`, because `Aspire.Hosting` now brings in a patched version itself. The gRPC, SignalR, SSE and WebRTC protocol packages and `Bielu.Arazzo.NET.Readers` no longer reference `YamlDotNet`, which they still get through their other dependencies.

- [#539](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/539) [`c71f2e8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c71f2e83f1240e7f08ee82af1609f28ff786d635) Thanks [@bielu](https://github.com/bielu)! - `Bielu.Overlay.NET` evaluates JSONPath with `Meziantou.Framework.JsonPath` (MIT) instead of `JsonPath.Net`, whose NuGet packages carry an Open Source Maintenance Fee agreement. It follows RFC 9535 more strictly, so check overlay targets that use these:

  - `^` and `$` in a `match()` or `search()` pattern are ordinary characters, not anchors. `match()` always covers the whole value, so use `match(@.name, 'x-.*')` instead of `search(@.name, '^x-')`.
  - `match()` covers the whole value for patterns with alternatives too: `match(@.name, 'a|b')` no longer selects `abc`.
  - A few malformed paths are now errors, such as spaces inside the brackets of a name or index compared in a filter (`@[ 0 ] == 1`).

## [3.9.1] - 2027-01-02

### Patch Changes

- [#535](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/535) [`336e3f5`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/336e3f5f9bc6dc456f241accd05a93d5f0bcc608) Thanks [@bielu](https://github.com/bielu)! - `Bielu.Arazzo.NET` no longer depends on `JsonSchema.Net`. Workflow inputs are still checked to be a well-formed JSON Schema, and the error now says where the problem is. Validating a document twice no longer fails on inputs with an `$id`, and inputs can have keywords JSON Schema doesn't define, such as `x-` extensions.

- [#537](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/537) [`4972ca0`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4972ca07ac14239a808dc3b4f94348d0c7e02745) Thanks [@bielu](https://github.com/bielu)! - Security: the Scalar `.Aspire` packages now require MessagePack 2.5.315, which refuses malformed LZ4 blocks that could expose pooled memory. Microsoft.OpenApi is updated to 2.13.1 on .NET 10 and 3.11.1 on .NET 11.

- [`24ce9a5`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/24ce9a5844691e8c93712a67b49a8922b12e122c) Thanks [@bielu](https://github.com/bielu)! - Security: YAML documents whose aliases form a cycle, or expand to an excessive size or depth, are now refused before they are read, by the Arazzo, Overlay and OpenRPC readers, the AsyncAPI merger and the command-line tools. The merger skips such a source, as it does one that is unavailable. An alias placed before its anchor, which YAML does not allow, is refused as well. `Bielu.Spec.Shared` exposes the check as `YamlAliasGuard.ThrowIfUnsafe`. ByteBard.AsyncAPI.NET is updated to 4.0.2, which fixes the same problem in its reader.

## [3.9.0] - 2026-12-31

### Minor Changes

- [#516](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/516) [`bcdde43`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bcdde43fe68d6993ad784a41338ecec7ecf422f5) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.Arazzo.Scalar.Runner.Aspire`: `WithArazzoRunner()` lets readers run Arazzo workflows from a Scalar.Aspire API Reference resource. The `@bielu/scalar-arazzo-runner` module reads `brokerPath` and `askExtension` from its URL.

- [#514](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/514) [`0b43001`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/0b43001a0d4edc83e34e759666c2b39627777758) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner fills in the parameters in a channel's address, also in the topic or queue its binding names: from the step's parameters, the message a step sends, or their defaults. Before, it took `{id}` for part of the name.

- [#513](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/513) [`c58fed2`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c58fed25a475d10efe95b38992d831838992b65e) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner sends cookie parameters, and API keys in a cookie, when its calls go through Scalar's proxy. Without the proxy, it says that a cookie needs it.

- [#511](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/511) [`8bdbc0c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/8bdbc0cb93fa4b97bb9fb5bcaa8394c9b993ab02) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner runs the workflows in a workflow's `dependsOn` first, each once per run, and gives their inputs and outputs as `$workflows.<id>`. It asks for the required inputs that have no default. Before, such a workflow failed.

- [#520](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/520) [`9d46e23`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9d46e231b09f54ad90ba59ad3e8915f7da0a73ad) Thanks [@bielu](https://github.com/bielu)! - `Observe()` on an Arazzo step, written as `x-observe`, marks a message that others exchange. The Arazzo runner waits to see it on the channel, instead of sending it, and leaves it for the step that receives it. A correlation id on such a step is no longer reported by `BARAZZO005` or the document validation.

- [#512](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/512) [`58c0859`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/58c085915a59414e148dcf70585b13a893cc21c2) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner makes the HTTP calls of a run through Scalar's proxy (`proxyUrl`), when Scalar's own Test Request would. If your page already sets one, it now also receives the credentials and bodies of workflow calls; `WithArazzoRunnerOptions(runner => runner.IgnoreProxy = true)` (`ignoreProxy` in the npm package) keeps calling the APIs directly.

- [#523](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/523) [`8d9ae14`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/8d9ae14675fb2e280dbf52035136f3e92f2dc77e) Thanks [@bielu](https://github.com/bielu)! - **Run** asks the reader to sign in when a workflow needs credentials that are missing or expired: in the provider's window for OAuth 2 and OpenID Connect, or in a prompt with Scalar's own fields for a user name and password, a token or an API key. The workflow runs right after.

- [#519](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/519) [`8bed2be`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/8bed2bea80020662c752f8bea3b26bfbdfc7f610) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner sends to and receives from SignalR hubs, from the browser and without the broker bridge. All steps of a run share one connection per hub, signed in with the credentials of Scalar's Authentication section.

- [#515](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/515) [`4dc5465`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4dc54657eeb2fdddcc0da7c1e455f091cc7fdac5) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner evaluates XPath 3.1 in success criteria, selectors and payload replacements, over responses, messages and payloads that are XML.

- [#521](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/521) [`165127e`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/165127e7e10f9b9033c9b525744d26cb065b1164) Thanks [@bielu](https://github.com/bielu)! - `KafkaConnectionOptions.ReadPayload` turns the bytes of a tailed Kafka message into text, so the broker console shows, and the Arazzo runner receives, messages in Avro or Protobuf. Without it, messages are read as UTF-8, as before.

### Patch Changes

- [#528](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/528) [`86564c7`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/86564c7b3b966ec02a4249caa216aad77f4f9be6) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner sends the broker bridge only the credentials the channel's own servers ask for. It sent the first that were entered for any server of the AsyncAPI document, which could be the token of a SignalR hub. For a hub that takes a user and password or a token, it now uses or asks for the token, as only that can be sent.

- [#526](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/526) [`023a718`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/023a718165be2c90653668f3350c492f64964004) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner listens on a channel whose address the inputs give before it runs the workflows the workflow depends on, so it no longer misses a message those have sent. It also no longer connects to a hub at the literal `{placeholder}` while the value is still to come from an earlier step.

- [#534](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/534) [`3abd1a3`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/3abd1a3b3598ddaa0e00d05ae1d462e7f123b90a) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner also listens in time on a channel whose address comes from a workflow in `dependsOn` that ran already, when a workflow that runs later receives from it. A message an earlier step had sent was missed.

- [#533](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/533) [`a906c6f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/a906c6f74ac4b4ee2a17ad41c7e6ac736b22fb4a) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner sends the broker bridge the credentials of the server whose connection it uses. For a channel on several servers it could send those of another one. When the servers have different credentials, a bridge that needs some to list its connections gets those selected in the Authentication section, and a run asks for those of every server, unless one of them needs none.

- [#524](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/524) [`7728b3a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7728b3ac1a89a3cfaece4ada2d3464039a93ff5e) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner decides per call which credentials it needs. A SignalR hub is only sent the credentials its own server asks for: a hub on a public server got the token meant for another server of the same document, and a hub on a private one connected without asking to sign in. **Run** no longer asks for a cookie or API key that the workflow obtains itself, does ask when the cookie that was entered can't be sent, as without a proxy, and a step that sets one of two required schemes is sent the other.

- [#528](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/528) [`6aeb85f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6aeb85fceaaedad7179ceaae2e63d36a8c3a3a23) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner no longer leaves out the token a call needs because the step sets a `Cookie` header that call can't send: without a proxy, the browser drops it. The credentials that were entered are sent, or asked for before the run.

- [#532](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/532) [`e382ae9`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e382ae98ddcd30cc5966a75081f554ed71ff08ce) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner's dialog shows whatever Scalar version the page has. With another version of Scalar's modal than the one bundled, such as in `@scalar/api-reference` 1.89.0, it opened but stayed transparent, so **Run** seemed to do nothing.

- [#529](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/529) [`3d52ef4`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/3d52ef4bede59038b7003485758f469f60342bb7) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner listens on a channel with parameters in its address as soon as that is known, also when a workflow receives from it that only runs later, as a step or by a `goto`. A message an earlier step had sent was missed.

- [#530](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/530) [`848e8c4`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/848e8c4b34bd8c79df1968f19fa76b3b08617f40) Thanks [@bielu](https://github.com/bielu)! - The run details of the Arazzo runner hide an API key a step sets itself, such as one from a sign-in step, wherever its value turns up. Only the keys entered in Scalar were hidden in the request.

- [#525](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/525) [`205650c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/205650c52e2d22d0897aec1b7be61af6dc5d14cb) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner no longer runs a workflow twice that others depend on, when it had already run by a `goto` and went on to another workflow itself. Its calls were repeated, although they had succeeded.

- [#527](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/527) [`2395d37`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/2395d3702f343025a455e19d7d62639e6b1d03a4) Thanks [@bielu](https://github.com/bielu)! - The run details of the Arazzo runner hide a password inside XML too when it has characters XML escapes, such as `&` or `<`. What is sent was and is the password itself.

- [#522](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/522) [`ba3bafb`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/ba3bafb7be325cab8c8c0d0d7a360156b58d4230) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view finds the channel a step targets in an AsyncAPI 2.x document. Scalar upgrades such a document to AsyncAPI 3 and renames its channels, so the view reported a declared channel as one "the loaded source doesn't declare" and didn't show or link it.

## [3.8.0] - 2026-12-27

### Minor Changes

- [#491](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/491) [`d96d3b8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/d96d3b8243d032c5e3829d13fa2d3149bdeacfae) Thanks [@bielu](https://github.com/bielu)! - `ArazzoStepBuilder.Ask` has a workflow ask the reader for inputs during a run, and `OnAnswer` goes to a step by the answer. An input the workflow doesn't have, or an answer its schema doesn't allow, fails when the document is built.

- [#483](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/483) [`7cf7dff`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7cf7dffb52bf5edbc843d0777e4436685ff603dc) Thanks [@bielu](https://github.com/bielu)! - Arazzo in Scalar: other plugins can add buttons to a workflow (`arazzo.workflow.actions`) and an authentication section to the document (`arazzo.document.authentication`), and the workflow overview shows the progress of a run, in colours and in words. The helpers such a plugin can share are exported one by one (`@bielu/scalar-arazzo/helpers/…`).

- [#489](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/489) [`b8f7f17`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b8f7f1708512d63a6b7f5967ab56a6e5b86562de) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner in Scalar can ask the reader during a run: a step with `x-ask` waits for inputs of the workflow, such as approving or rejecting what a message said, with a button per choice.

- [#484](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/484) [`94b5bba`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/94b5bba2999811daa4d29eafdcacb4adbb504d84) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.Arazzo.Scalar.Runner`, which lets readers run Arazzo workflows from Scalar. `MapScalarArazzoRunnerAssets()` serves the plugin and `WithArazzoRunner()` loads it, next to `WithArazzo()`. Without it, workflows are only shown.

- [#482](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/482) [`3e6a2d1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/3e6a2d1a0a316fe711e2c130b90b03e43d9816c6) Thanks [@bielu](https://github.com/bielu)! - New layout for the broker console in Scalar: a list of channels next to the message to publish and the messages received, which open to show their key, partition, offset, headers and formatted payload. The connection picker only appears when there is more than one connection to choose from.

### Patch Changes

- [#503](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/503) [`7e1db8d`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7e1db8dd0a28e095bfcaa7f511001cc8ecca9af7) Thanks [@bielu](https://github.com/bielu)! - `Bielu.AspNetCore.Arazzo.Scalar.Runner` depends on `Bielu.AspNetCore.Arazzo.Scalar`, so installing the runner is enough for the documented setup to compile.

- [#493](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/493) [`bc9071b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bc9071bb0ad7742ef3882192740a2e391486b673) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner passes on what the reader answered in a nested workflow: `$workflows.<id>.inputs` had the inputs that workflow was called with, so the calling workflow could go on as if nothing was answered.

- [#507](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/507) [`502a67a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/502a67abdaed1528ae52f90a262b9026dbc55f04) Thanks [@bielu](https://github.com/bielu)! - When a server does not answer, the Arazzo runner names the path of the operation as it is written in the document (`/reset/{code}`), rather than with the values filled in: one of them could be a password.

- [#499](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/499) [`6c0d5d8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6c0d5d817ba156630a86139a8fd011e5707f73f4) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner fills in a new UUID for each run also when the inputs are edited as JSON. Two runs sent the same one, so the second could take the first one’s messages for its own.

- [#494](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/494) [`853c837`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/853c8374eee411f62fb11e2627e7a2b11fda9853) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner only uses a broker connection named like a server of the channel that speaks the same protocol. In a document with Kafka and MQTT servers, a Kafka message could go to a connection named like the MQTT server.

- [#498](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/498) [`7a9fa3b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7a9fa3b8b64e4a2a67af2f5b7001a26e2bfbf70e) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner no longer runs a nested workflow whose `dependsOn` workflows did not succeed earlier in the run. The step that invokes it fails before any call, as starting such a workflow directly did.

- [#506](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/506) [`73a2f53`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/73a2f53c710784234d42ada52c8a8611442f8f0e) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner hides the passwords of a run wherever they are shown: when a request sends one under another name or inside a text, when an answer repeats it, and in error messages.

- [#495](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/495) [`dc71cb2`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/dc71cb269fa63dae0aa72a4c1364a72880a9e440) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner keeps the passwords of a run hidden in its steps when the form is edited afterwards, and hides them as well when the inputs are edited as JSON. Passwords inside objects and lists are hidden too, and so are those in the URL of a request.

- [#497](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/497) [`27e2b08`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/27e2b0819a914fc97764f003cbba2c426e8b884b) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner asks again when a `retry` action first runs a step with `x-ask`, instead of using the answer given about the earlier details.

- [#505](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/505) [`9d4b711`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9d4b71112dba26b84ea68f4d07bf585962b57786) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner follows the new answer when a `retry` action first runs a step with `x-ask`: rejecting no longer repeats the call that was approved before. It does not repeat the failed step either when the step or workflow the `retry` names fails or cannot be found.

- [#509](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/509) [`990cbde`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/990cbdeec375dd7189126bb415604c905916e33a) Thanks [@bielu](https://github.com/bielu)! - When a `retry` action asks again, the Arazzo runner also compares which question was answered. A yes to rejecting an order counted as the same answer as the earlier yes to approving it, and the order was approved again.

- [#508](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/508) [`3f0e92f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/3f0e92f083bf3107aa7ec0ca0702bdf395b9841a) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner refuses to send to a channel whose servers it cannot tell apart, also when Scalar resolved the references to them. With two servers defined the same, it used the connection of the first.

- [#496](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/496) [`ebb4e53`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/ebb4e530e9f12cb503bb4608d681c16d5631278b) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner keeps to the `timeout` of a step that sends a message while the broker bridge does not answer. The step waited for as long as another step’s request for the connections did.

- [#510](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/510) [`bee9483`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bee94831bb60c462c8d06a0831ab012260f44c26) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner also refuses a channel on servers it cannot tell apart when their properties are in another order. It used the connection of whichever server was written the same way.

- [#500](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/500) [`9dddfe1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9dddfe1dba72521f43dc47ab4f1ee2df4dd8d140) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner reads an input whose name ends in a dot (`$inputs.decision.`), so an `OnAnswer` on it is followed.

- [#501](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/501) [`46b5a97`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/46b5a972d9cdf61b083ebb5b137183a473f8d092) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view reads the `pattern` of an input in linear time, also one with many unclosed group names.

- [#483](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/483) [`55968d7`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/55968d72c2d81bec66ae4e6dfbf78a86c9daddad) Thanks [@bielu](https://github.com/bielu)! - Arazzo in Scalar: a page whose source documents finished loading while the workflows were being set up no longer misses them until a reload.

- [#481](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/481) [`aa703de`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/aa703de18a99b15511360580142f1a80be3a20ab) Thanks [@bielu](https://github.com/bielu)! - The SignalR, gRPC and broker consoles for Scalar, and their sidebar entries, are only shown in AsyncAPI documents that have something for them, no longer in OpenAPI and Arazzo ones too. They also line up with Scalar's content column instead of filling the page.

## [3.7.0] - 2026-12-25

### Minor Changes

- [#451](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/451) [`472b94f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/472b94f7f7d904a625a8fd7395315734664d7a2c) Thanks [@bielu](https://github.com/bielu)! - The `dotnet new` templates add an `AGENTS.md` that tells coding agents how the project is laid out, that `[SendOperation]` and `[ReceiveOperation]` are chosen from the application's point of view, and where to get the `api-descriptions` agent plugin. Pass `--AgentsMd false` to leave it out.

### Patch Changes

- [#457](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/457) [`1087751`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/108775182470b1c7e255719c338dcc07497c77b0) Thanks [@bielu](https://github.com/bielu)! - Arazzo: steps against a self-wired OpenAPI source are checked against the document as it is served, so OpenAPI 3.2 (the default on .NET 11) works.

  - `ArazzoStepBuilder.OperationPath` writes a method OpenAPI has no field for, such as `COPY`, as `#/paths/{path}/additionalOperations/COPY` (OpenAPI 3.2) instead of `#/paths/{path}/copy`, which no served document contains. `QUERY` keeps its own `query` field.
  - `OpenApiSourceResolver` resolves a self-wired document as the JSON `MapOpenApi()` serves at its `OpenApiVersion`, with the rules of `OpenApiJsonSourceResolver`. Startup validation now passes a reference only when it resolves in the served document: `additionalOperations` pointers resolve, a `QUERY` or `COPY` step against a document served at 3.1 (which has no place for either) fails, and an `operationId` under `webhooks` or in a callback is found.
  - `OperationPath` writes a literal `%` in a path or method as `%25`, since the pointer sits in a URI fragment that resolvers percent-decode: `/files/a%20b` becomes `#/paths/~1files~1a%2520b/get`.

- [#470](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/470) [`5b15582`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5b15582b994f9d29a51220fd5539d03a7dc1094e) Thanks [@bielu](https://github.com/bielu)! - The Data flow details list a value read both whole and through a JSON Pointer (`$steps.getBank.outputs.bank` as the request body, `$steps.getBank.outputs.bank#/id` as a path parameter) once per way it is read, each with its own schema and uses, instead of one entry with the pointer's schema. The Data flow arrows name the pointer a value is read through as well (`banks#/count`, `bank#/id, etag`), so an arrow no longer reads as carrying the whole object when only one property flows.

- [#472](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/472) [`11520ae`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/11520ae59792190b8beebcbf0a56cd20c3d6a696) Thanks [@bielu](https://github.com/bielu)! - The Data flow view tags each value on an arrow with where it comes from, in its own colour: `body` or `header` of an HTTP response, `HTTP` for `$statusCode`, `$url`, `$method` and `$request.*`, `payload` of a message, a message header named by the protocol of its channel (`kafka header`, `sqs header`, or `message header`), or `input`. The legend lists the tags in use, and the flow details gain a Kind line; an HTTP call value gets the schema its kind has (a status code is an integer).

- [#463](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/463) [`b8db3df`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b8db3df7ae463e869716dc1b1d0f33a53e6f39c9) Thanks [@bielu](https://github.com/bielu)! - Arazzo for Scalar: Markdown in descriptions (workflows, steps, operations, request bodies, schema properties) now renders with Scalar's own Markdown styles, so headings, lists, tables and code blocks look as they do in Scalar's OpenAPI reference instead of reading as plain text (#461).

- [#456](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/456) [`044b09f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/044b09f7a03cbf45e1c4eccbc4bc3bbc6d04b2de) Thanks [@bielu](https://github.com/bielu)! - Arazzo for Scalar: a step that targets an OpenAPI 3.2 `query` operation, or an `additionalOperations` entry such as `COPY`, now resolves, by `operationId` or by `operationPath` (`#/paths/~1orders/additionalOperations/COPY`), and shows its method and path. An `operationPath` that points at a Path Item field that is no operation, such as `servers`, is no longer taken for one.

  A step on one of two methods that differ only in case (`COPY` and `copy`, distinct operations in OpenAPI 3.2) links to its own sidebar entry.

- [#479](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/479) [`66e6e97`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/66e6e97675c9d78fe2b2590c9ca51db8ab98894e) Thanks [@bielu](https://github.com/bielu)! - Arazzo for Scalar: a step's operation shows its summary under the call signature, beside its document's title, in place of its `operationId` (`Get a bank · Bank API` rather than `GetBank · Bank API`), and no longer repeats the summary on a line of its own. The `operationId` stays as the summary's tooltip, and is still shown when the operation has no summary (#478).

- [#465](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/465) [`0008156`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/00081563f3ac55f31b7fe9b24743da42f43fdb43) Thanks [@bielu](https://github.com/bielu)! - Arazzo for Scalar: when the view is narrower than 960px, a workflow's overview now comes right after its description, before the inputs and steps, instead of after the last step. Wider views keep it beside the steps (#461).

- [#477](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/477) [`3b0a3ea`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/3b0a3ea2c16e3ac0e1a4abd3b736db37c3bd85b7) Thanks [@bielu](https://github.com/bielu)! - Arazzo for Scalar: the Data flow details show the schema of a value a step reads from a response header (`$response.header.etag`), found in the Header Object the operation's response declares. The header name is matched without regard to case, as HTTP headers are (`etag` finds `ETag`), a `$ref` to `#/components/headers/…` is followed, and a header given by `content` or (Swagger 2.0) by its own `type` is read as well. Before, every response header showed "No schema found" (#476).

- [#464](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/464) [`379c9d3`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/379c9d37d337e3a60efb6f071e08a781e3bbe5cd) Thanks [@bielu](https://github.com/bielu)! - Arazzo for Scalar: steps now start collapsed, each showing its one-line summary, so a long workflow reads as a list of its steps. "Expand steps" opens them all, the chevron opens one, and clicking a step in the overview still opens it. A page opened on a step's own link starts with that step open (#461).

- [#458](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/458) [`2937230`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/29372304ec598478f787219d9ebd4429a5145671) Thanks [@bielu](https://github.com/bielu)! - Arazzo for Scalar: a step that targets an OpenAPI webhook (OpenAPI 3.1+), by `operationId` or by `operationPath` (`#/webhooks/orderShipped/post`), now resolves, and its link opens the webhook in Scalar's sidebar.

  Operations declared beside a Path Item `$ref`, under `paths` or `webhooks`, now resolve along with the ones in its target, and a webhook step lists the parameters of its Path Item.

- [#468](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/468) [`ede7e51`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/ede7e51f9a46fff3b9eb9f55d74c45a06a732855) Thanks [@bielu](https://github.com/bielu)! - LikeC4 for Scalar: Markdown in view descriptions and dynamic-view step notes now renders with Scalar's own Markdown styles, so headings, lists, tables and code blocks no longer read as plain text.

- [#467](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/467) [`24970f5`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/24970f55b9f10e4f72f643e4419cad090d3788ad) Thanks [@bielu](https://github.com/bielu)! - OpenRPC for Scalar: Markdown in descriptions (the document, methods, components, schemas, examples) now renders with Scalar's own Markdown styles, so headings, lists, tables and code blocks no longer read as plain text.

- [#454](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/454) [`b17440f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b17440f1d346f9f502743c3061c7524862a2f648) Thanks [@bielu](https://github.com/bielu)! - The `asyncapi-signalr` and `asyncapi-grpc` templates map the Scalar console's script (`MapScalarSignalRAssets()`, `MapScalarGrpcAssets()`), and the gRPC one enables gRPC-Web, so the interactive console loads in a new project.

## [3.6.3] - 2026-12-22

### Patch Changes

- [#438](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/438) [`be3fb59`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/be3fb597dcb05b83cc09f03381500ac4f716a82b) Thanks [@bielu](https://github.com/bielu)! - Update YamlDotNet to 18.1.2, which addresses GHSA-r5w3-c3gf-w53h (a small YAML document could crash the process), and reference it directly from the packages that otherwise bring in an older version through ByteBard.AsyncAPI.NET.Readers or Aspire.Hosting. A YAML document with an alias that refers to a node containing it is now rejected with an error instead of overflowing the stack.

## [3.6.2] - 2026-12-18

### Patch Changes

- [#434](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/434) [`5a37a7b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5a37a7b69bc7f71f35493aa92a0121068214b650) Thanks [@bielu](https://github.com/bielu)! - AsyncAPI 2.x documents list every message of a channel's operations. A channel's send (or receive) operations are now written as its one `subscribe` (or `publish`) operation, with each of their messages under `message.oneOf`, instead of only the first operation and its message. This happens when a channel carries several message types, each with an operation of its own, such as several Wolverine routes to one Kafka topic. The written operation keeps a summary or description only when the merged operations share it. A channel with one operation per action is written as before.

## [3.6.1] - 2026-12-17

### Patch Changes

- [#432](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/432) [`0d35909`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/0d359092fe76ecdcc3f555753ecb802c630d1c35) Thanks [@bielu](https://github.com/bielu)! - Wolverine operation ids no longer move when the document's tag filters leave an operation out. A kept operation could take the id of a removed one (`send.review.route.second`, the qualified id of another message's second route), so an Arazzo step using that id resolved to a different operation. Wolverine's operations now keep the ids they have in the unfiltered document. An id held by an `[AsyncApi]` attribute operation that the tags leave out is not reserved, as that operation is gone before Wolverine's routes are documented. A message's routes are also sorted by endpoint URI, since Wolverine doesn't list them in a stable order and the order decides which route gets the short id.

## [3.6.0] - 2026-12-17

### Minor Changes

- [#424](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/424) [`282b6c1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/282b6c13b6e7c8f4f94c2f01bdd576c38fabf6b4) Thanks [@bielu](https://github.com/bielu)! - The Wolverine integration reads `[AsyncApiTags]` on message classes: every route and listener of a tagged message gets its tags, and the document's `AddIncludedTag`/`AddExcludedTag` now decide which Wolverine messages are documented, as they already did for `[AsyncApi]` members. One app can serve a document per audience, such as one with only the messages tagged for a partner.

### Patch Changes

- [#426](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/426) [`eb78cee`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/eb78ceeae7e4eef70fa2ee67669e7e82a404adef) Thanks [@bielu](https://github.com/bielu)! - Arazzo startup validation resolves a `channelPath` into an AsyncAPI 2.x source by the channel's address, its key in the document as written. ByteBard keys a 2.x channel by an id made from the address (`orders.created` becomes `orderscreated`), so a step pointing at a 2.x document's channel failed validation with the key that resolves in the served document. AsyncAPI 3 channels still resolve by id only.

- [#427](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/427) [`26783a0`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/26783a0e2231dc35324831c648ae6dc61da66a44) Thanks [@bielu](https://github.com/bielu)! - Arazzo startup validation resolves a `channelPath` into an AsyncAPI 2.x source only by a key the served document has: the channel's address, or a channel `$ref`'s own name. A 2.x step that names the sanitized key BARAZZO009 used to recommend (`ordersidshipped` for `[Channel("orders/{id}/shipped")]`) now fails startup, since the served document has no channel by that key; use the channel's address instead. An address that equals another channel's sanitized key now resolves to the channel at that address.

- [#430](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/430) [`9b9cc78`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9b9cc786adebaa588f2d60f60a9ec876dbeb8adb) Thanks [@bielu](https://github.com/bielu)! - BARAZZO009 knows the AsyncAPI version of the document a `Channel` step's source is bound to. For a document whose `AddAsyncApi` lambda sets `AsyncApiVersion = AsyncApiVersion.AsyncApi2_0`, a step naming the channel's address (`orders/{id}/shipped`) is no longer reported, and one naming the sanitized key (`ordersidshipped`), which the served 2.x document doesn't have, is reported with the address to use. When the version isn't a constant, or is set outside the document's `AddAsyncApi` lambda, either form is accepted and neither is suggested.

- [#428](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/428) [`1e03e72`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1e03e725b11a9ed4c4e14dd6407c9ccc4a2b94b1) Thanks [@bielu](https://github.com/bielu)! - A Wolverine SignalR route that the document's tag filters leave out no longer needs a mapped Wolverine hub. Reserving stable channel keys tried to resolve every endpoint's address, so a Kafka-only document filtered with `AddIncludedTag` threw `InvalidOperationException` when an untagged message was routed to an unmapped SignalR hub. A route the document does describe still throws, as before.

- [#429](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/429) [`65471ec`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/65471ece26455fe66958ba09d7ce60063ffcc35b) Thanks [@bielu](https://github.com/bielu)! - Wolverine reply channels keep the keys they had in 3.5.0. Channel keys for tag filtering were reserved for every route and listener before any reply was added, so a listener whose address matched an earlier reply's key (`receive.quotes.get-quote.reply`) took that key and moved the reply to `….reply.2`, and an existing pointer to the reply resolved to the listener. Keys are now reserved in the order channels are added without filters, each listener followed by its reply, including replies of listeners the tags leave out.

## [3.5.0] - 2026-12-12

### Minor Changes

- [#396](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/396) [`d3dea65`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/d3dea65f50bba45ec9c0110b31d00b087c2adc6c) Thanks [@bielu](https://github.com/bielu)! - New package `Bielu.AspNetCore.Overlay` holds the spec-neutral overlay pipeline (`OverlayPipeline`, `OverlaySource`, `OverlayDocumentFormat`, `OverlayApplicationException`). These types moved out of `Bielu.AspNetCore.AsyncApi.Overlay`, so an integration can apply overlays without depending on the AsyncAPI core. Their namespace, `Bielu.AspNetCore.Overlay`, is unchanged, and `Bielu.AspNetCore.AsyncApi.Overlay` references the new package and forwards the types, so existing code and compiled assemblies keep working.

- [#404](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/404) [`dba7c31`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/dba7c313f89103f94e0b284939e2dbac2771aab0) Thanks [@bielu](https://github.com/bielu)! - `AsyncApiOptions.AddMemberFilter((type, member) => ...)` leaves the declared members a predicate rejects out of a document. It plugs into the same filtering API versioning uses, so it runs before any channel, message or operation is built and works with the source-generated metadata provider too. A new Filtering article lists every way to narrow a document.

- [#407](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/407) [`1c84010`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1c840107042d2988c2797203be8f0ff4e05a3308) Thanks [@bielu](https://github.com/bielu)! - `AsyncApiOptions.AddIncludedProtocol("kafka")` (or the `IncludedProtocols` set) narrows a document to the servers of the listed protocols and the channels on them. A channel without servers is kept only when it has a binding of one of the protocols. Operations on removed channels are removed too. The filter runs after the document transformers, so it also covers channels that integrations such as Wolverine add.

- [#405](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/405) [`ccb5f88`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/ccb5f882bf8b2ba51860e375143283f9e2031128) Thanks [@bielu](https://github.com/bielu)! - New `[AsyncApiTags("billing", ...)]` attribute tags an `[AsyncApi]` class or one of its `[Channel]` members. The tags are added to every operation the member declares, and `AsyncApiOptions.AddIncludedTag(...)` / `AddExcludedTag(...)` (or the `IncludedTags` / `ExcludedTags` sets) keep or leave out members by them. Filters also match the `Tags` already set on `[SendOperation]` / `[ReceiveOperation]`. The source generator carries the tags too, through the new `Tags` property of `AsyncApiTypeMetadata` and `AsyncApiMemberMetadata`.

  A tag name that is not a valid component key (anything beyond ASCII letters, digits, `.`, `-` and `_`, such as `quoted "tag"`) is now registered in `components.tags` under a sanitized key (`quotedtag`, then `quotedtag-2` for another name that sanitizes alike), keeping its name on the Tag Object. This also applies to the tags of `[Message]`, `[SendOperation]` and `[ReceiveOperation]`, which were registered under their raw names before.

  When a filter (`AddIncludedChannel`, `AddMemberFilter`, or a tag filter) leaves out the channel or messages an operation's reply points at, the reply drops those references instead of dangling: missing reply messages are removed, and a reply left with no channel keeps only its address, or is removed.

- [#401](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/401) [`b426161`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b4261612fa6faac6674cdd945be39dc38028ab40) Thanks [@bielu](https://github.com/bielu)! - AsyncAPI 2.x documents for consumers that read an earlier 2.x version, such as Confluent's AsyncAPI tooling (2.4.0):

  - `AsyncApiOptions.SpecVersion` declares an earlier minor version than the writer's (`2.6.0` for `AsyncApiVersion.AsyncApi2_0`, `3.1.0` for `AsyncApiVersion.AsyncApi3_0`), for example `"2.4.0"`, in the served and build-time documents alike. It must be a `major.minor.patch` version with the same major version as `AsyncApiVersion` and no newer than the writer's, or generation fails. The merger and the CLI keep declaring the writer's version. Only the declared version changes: leave out fields the declared version doesn't know, such as a 2.5 server's `tags`.
  - A 2.x document without channels is served with an empty `channels` object, which the specification requires and allows to be empty, instead of failing with "AsyncAPI 2.x requires at least one channel".
  - `WolverineAsyncApiOptions.IncludeActions(...)` limits a Wolverine document to `AsyncApiAction.Send` (the messages the application routes to an endpoint) or `AsyncApiAction.Receive` (its listeners), with the channels and messages only those operations use.

- [#394](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/394) [`c245fc5`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c245fc53ba26563b1e280d9d7e2faaedbd26c53b) Thanks [@bielu](https://github.com/bielu)! - New package `Bielu.AspNetCore.OpenRpc`: generates OpenRPC documents for JSON-RPC servers in ASP.NET Core apps.

  - `AddOpenRpc(options => options.AddMethods<Calculator>())` describes the public instance methods of a JSON-RPC target class. Parameters become params, the return type (tasks unwrapped) the result, and object types become `components/schemas` entries.
  - Methods are described further with `[OpenRpcMethod]` (name, notification) and `[OpenRpcError]`, plus ASP.NET Core's `[EndpointSummary]`, `[EndpointDescription]`, `[Tags]`, `[ExcludeFromDescription]` and `[Obsolete]`.
  - `MapOpenRpc()` serves the documents (JSON, or YAML for a `.yaml` route) with ETags. The documents are also written at build time by `dotnet getdocument`, listed by the API catalog and MCP server, and returned for `rpc.discover` by `GetOpenRpcDiscoveryDocumentAsync()`.
  - Documents are validated when built. Document transformers, serialized-document transformers and custom `IOpenRpcMethodProvider`s extend them.

- [#399](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/399) [`a81776a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/a81776a9c0b9ea54a184eea81943e47704e9d4b6) Thanks [@bielu](https://github.com/bielu)! - New .NET tool `Bielu.OpenRpc.Cli` (`dotnet openrpc`) with three commands:

  - `validate` reports the reader's and `OpenRpcValidator`'s errors and warnings, for paths or globs, as text or JSON, failing on warnings with `--strict`.
  - `diff` compares two documents the way a client sees them (removed methods, new required params, reordered or inserted params, changed schemas are breaking; additions, optional params, documented errors and deprecation are not), as text, JSON or Markdown, failing on breaking changes with `--fail-on-breaking`. Methods listed through a `$ref` are resolved within the document; one that does not resolve is reported as a warning. A document the reader reports errors for is not compared.
  - `convert` converts a document between JSON and YAML. A document `validate` would report errors for is not converted; warnings do not stop it.

- [#392](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/392) [`af5159b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/af5159ba7c5bae36fa4e198837567a50fd15f4b0) Thanks [@bielu](https://github.com/bielu)! - New package `Bielu.OpenRpc.NET`: a framework-free object model for the [OpenRPC Specification](https://spec.open-rpc.org/) (1.0.x to 1.4.x), the description format for JSON-RPC 2.0 APIs. It writes documents as JSON (`OpenRpcJsonWriter`) or YAML (`OpenRpcYamlWriter`). `OpenRpcValidator` checks the rules the types cannot:

  - method names, param names and error codes are unique;
  - required params come before optional ones;
  - internal `$ref`s resolve to the right section of `components`;
  - extension fields start with `x-`.

  It warns about method names using the reserved `rpc.` prefix (other than `rpc.discover`), error codes in JSON-RPC's reserved range, undefined server URL variables, and example results on methods without a result.

- [#393](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/393) [`3d09cce`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/3d09cceb0c32c7f57b2cb774be4f9a0c0ba640db) Thanks [@bielu](https://github.com/bielu)! - New package `Bielu.OpenRpc.NET.Readers`: reads OpenRPC documents from JSON or YAML (`OpenRpcStringReader`, `OpenRpcTextReader`, `OpenRpcStreamReader`) into `Bielu.OpenRpc.NET` models. Malformed input produces diagnostics with JSON Pointer paths instead of exceptions, and missing required fields get defaults so the partial document can still be inspected. Unknown fields on objects that allow extensions are kept as extensions, so read-then-write round-trips; Error, Server Variable, Example Pairing, Components and Reference objects drop their unknown fields, `x-` fields included, with a warning. `OpenRpcReaderSettings.IgnoreUnrecognizedFields = false` also warns about each unknown field on an extensible object without an `x-` prefix.

- [#410](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/410) [`f6ca85e`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/f6ca85ef436fb6af36cde39de9ecd30ba268b1d6) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.OpenRpc.Scalar.Aspire`, which shows OpenRPC documents in a Scalar.Aspire API Reference resource. `WithOpenRpc()` loads the `@bielu/scalar-openrpc` plugin module from jsDelivr, pinned to the npm version released with it (`pluginUrl:` loads it from elsewhere), and `AddOpenRpcDocument("v1", "Calculator")` adds the document `MapOpenRpc()` serves (`/openrpc/{documentName}.json` by default) as a source of an API reference.

- [#409](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/409) [`992303a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/992303a0a3c23831644711b4e0af228382b905cc) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.OpenRpc.Scalar`, which shows OpenRPC documents in the Scalar API Reference with the `@bielu/scalar-openrpc` plugin. `MapScalarOpenRpcAssets()` serves the embedded bundle, `WithOpenRpc()` loads it on the page, and `AddOpenRpcDocument("v1", "Calculator")` adds the document `MapOpenRpc()` serves (`/openrpc/{documentName}.json` by default).

- [#397](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/397) [`e047037`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e04703706785a7300c33f5555761e6a6d6168443) Thanks [@bielu](https://github.com/bielu)! - New package `Bielu.AspNetCore.OpenRpc.StreamJsonRpc`. `options.AddStreamJsonRpcTarget<T>(targetOptions)` describes a StreamJsonRpc target the way `JsonRpc.AddLocalRpcTarget` exposes it:

  - `[JsonRpcMethod]` names and `[JsonRpcIgnore]` apply, also when set on the interface method a target method implements;
  - `[JsonRpcParameter]` names apply;
  - the `JsonRpcTargetOptions` method and parameter name transforms apply, to explicit names too;
  - single-object parameters are described by the properties deserialization fills, by name, keeping each property's own converter in its schema;
  - methods with named arguments only are by-name.

  `jsonRpc.AddOpenRpcDiscovery(services)` adds `rpc.discover` to a connection, returning the served OpenRPC document under any StreamJsonRpc formatter. Numbers stay exact where a .NET number type holds them. A fraction only `decimal` holds is a string under MessagePack, and a number beyond `double`'s range, or that `double` would turn into zero, is returned as its JSON text.

- [#413](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/413) [`246129a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/246129ad76063b84920afba328e94acb60394532) Thanks [@bielu](https://github.com/bielu)! - Call OpenRPC methods from Scalar: each method of an OpenRPC document gets a "Try it" console. The server's URL scheme picks the transport: `ws://`/`wss://` servers share one WebSocket per URL across methods and calls (responses matched to requests by `id`, server notifications shown in the log), `http://`/`https://` servers get one `POST` per call. Server variables start at their defaults and stay editable, as does the URL. The params editor starts from the method's first example pairing, else from its param schemas, shaped by `paramStructure` (an object by name, an array by position, switchable for `either`), and is checked as JSON before anything is sent. Calls can go out as notifications. Results and errors (code, message, data) are shown apart, with timings, next to a request/response log; "Check connection" calls `rpc.discover`. Browsers only let the page call an HTTP server on another origin when that server allows it through CORS.

- [#402](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/402) [`0d79193`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/0d79193c09e30ec6e5aff085ca711fb9e8f0db5b) Thanks [@bielu](https://github.com/bielu)! - `Bielu.Spec.Shared` has a new `JsonNodePlainObjectConverter.ToPlainObject(node, fractions)`, which converts a `JsonNode` tree to dictionaries, lists and primitive values for serializers that take plain .NET objects. `JsonNodeToYamlConverter` and the StreamJsonRpc `rpc.discover` method now share it, instead of each having its own copy.

  YAML output changes only for numbers no .NET number type can hold: a number beyond `double`'s range, such as `1e400`, was written as `.inf`, and one that rounds to zero, such as `1e-400`, as `0`. Both are now written as their text in a quoted string.

### Patch Changes

- [#417](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/417) [`9d59448`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9d594483c57e389c1660973c73346d81f9ce79de) Thanks [@bielu](https://github.com/bielu)! - Beta builds of the `.Aspire` Scalar packages (Arazzo, gRPC, SignalR, LikeC4, OpenRPC) now point `DefaultPluginUrl` at the beta npm bundle published with them. Before, a beta pinned the last stable bundle, and for a package with no stable release yet, an npm version that has no plugin module.

- [#399](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/399) [`c6a436c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c6a436c8a31f65abca30bdb682fda92edd4d536f) Thanks [@bielu](https://github.com/bielu)! - The `validate` and `lint` commands of `dotnet asyncapi`, `dotnet arazzo`, `dotnet overlay` and `dotnet openrpc` no longer stop when a `--file` glob points into a directory that does not exist. That pattern is reported as not found, and the other files are still checked.

- [#422](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/422) [`973e2d5`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/973e2d5577fed64c691c793b420c6954b1e31cc7) Thanks [@bielu](https://github.com/bielu)! - Update the .NET and ASP.NET Core package and template pins to the December servicing releases. The analyzer now uses System.Text.Json 10.0.16, which addresses GHSA-jhxf-6qff-p2jg and GHSA-mr7c-36pq-2g89. Build the repository with .NET SDK 11.0.101 or later.

- [#403](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/403) [`4c93393`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4c933932c5bd6ede3e5e6ee579911b1993155ac2) Thanks [@bielu](https://github.com/bielu)! - The Arazzo and LikeC4 Scalar plugins now bundle DOMPurify 3.5.1, which fixes a `SAFE_FOR_TEMPLATES` bypass (GHSA-hrxw-jjj6-2g2j) and an earlier advisory (GHSA-qm7q-q8h9-jg8q). Both plugins now require `dompurify` `^3.5.0`.

- [#419](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/419) [`89a1a06`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/89a1a067a698f61fc4902bb2af4c4c97f0b5c1bf) Thanks [@bielu](https://github.com/bielu)! - OpenRPC diff follows local JSON Pointer references inside schemas, including recursive schemas. A type change behind an unchanged reference can now fail `--fail-on-breaking`. Unresolved schema references report an incomplete comparison. Literal example values containing a `$ref` no longer trigger that diagnostic.

- [#420](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/420) [`5e7d376`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5e7d3760f4e92ab3418e1c6064425903ee47b630) Thanks [@bielu](https://github.com/bielu)! - The Scalar OpenRPC console rejects WebSocket replies with a missing or incorrect JSON-RPC version and still correlates each reply with its request ID.

- [#408](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/408) [`db2456f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/db2456f5c3a29715fe92c2283047cb605ab89a22) Thanks [@bielu](https://github.com/bielu)! - `dotnet openrpc diff --fail-on-breaking` no longer passes a comparison it could not complete. A param, result, error or method given through a `$ref` that does not resolve within its document (a reference to another file, say) used to be dropped silently, so a breaking change behind it went unreported, and an inline param or method compared against an unresolved reference was reported as removed. Every such reference, and every reference to another file inside a compared schema, is now reported as a warning naming the document, the path and the `$ref`, the affected params, result or errors are left out of the comparison rather than reported as changed, and `--fail-on-breaking` fails, saying the comparison was incomplete and listing the references. References to references within a document are followed. Without `--fail-on-breaking` the exit code is unchanged. Warnings now go to standard error, so `--format json` and `--format markdown` output stays valid.

- [#420](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/420) [`5e7d376`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5e7d3760f4e92ab3418e1c6064425903ee47b630) Thanks [@bielu](https://github.com/bielu)! - Generated OpenRPC schemas preserve nullable collection items and dictionary values on reflected method parameters and results. Duplicate RPC names now explain how to describe overloaded methods, which need a single OpenRPC entry per wire name.

- [#421](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/421) [`6233313`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6233313643410e0bdf501d4dffa8f6f93f650354) Thanks [@bielu](https://github.com/bielu)! - Preserve exact numbers typed into the Scalar OpenRPC console, and send methods without a result as notifications. Keep nullable collection items and dictionary values in OpenRPC schemas for DTOs. Ignore reordered JSON Schema `required` entries in OpenRPC diff. Remove dangling operation and server references when filtering AsyncAPI documents by protocol.

- [#418](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/418) [`5d81d5a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5d81d5a9a88b72ee085c248ed349792c923bc2d4) Thanks [@bielu](https://github.com/bielu)! - The Scalar OpenRPC console checks the JSON-RPC version and response ID for HTTP calls. An unrelated or malformed response appears as a failure. Protocol errors with a null ID remain visible, and an empty successful response still confirms a notification was sent.

- [#391](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/391) [`67ceb4a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/67ceb4aeaa28cbaeddc2b325d7ca0ae30cc91511) Thanks [@bielu](https://github.com/bielu)! - `Bielu.Spec.Shared`'s `JsonNodeToYamlConverter` now writes numbers built in memory as numbers. A `JsonValue` created from an `int`, `short`, `float` or other non-`long` number (for example `obj["code"] = 404`) was written as the quoted string `'404'`, and a `Guid` or `DateTime` value was written with its JSON quotes inside the YAML string. This affected YAML written by `Bielu.AspNetCore.AsyncApi.Overlay` and `dotnet-overlay apply` when a value did not come from a parsed document.

## [3.4.0] - 2026-11-29

### Minor Changes

- [#334](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/334) [`41af61d`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/41af61da0107e25774524ff5eb866e1f853f5dba) Thanks [@bielu](https://github.com/bielu)! - New `dotnet arazzo impact` command lists the workflow steps an OpenAPI or AsyncAPI change affects. It resolves every step against the source documents before (`--base name=path`) and after (`--head name=path`) the change. A target that no longer resolves is a breaking change (`--fail-on-breaking` exits 1). A target whose definition changed, with local `$ref`s followed so a payload schema edit counts, is listed for review. `--format markdown` renders a pull-request comment. `Bielu.Arazzo.NET` gains `ArazzoReferenceValidator.ResolveStepTargets`, which returns what each step's target resolved to (`ArazzoStepTarget`).

- [#333](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/333) [`9fca5dd`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9fca5dd543159864fb902d33ef821784e7ad2a84) Thanks [@bielu](https://github.com/bielu)! - `dotnet arazzo validate` can check every step's `operationId`, `operationPath` and `channelPath` against the OpenAPI/AsyncAPI files it targets. `--source <name>=<path>` names a file per source description, and `--resolve-local-sources` loads the sources whose `url` is a relative file path. This is the check `ValidateSourceReferencesOnStartup` runs in a live app, now available in CI without starting it. `Bielu.Arazzo.NET` gains the pieces behind it: `ArazzoReferenceValidator`, the file-based `OpenApiJsonSourceResolver` and `AsyncApiJsonSourceResolver`, and `ArazzoWorkspace.SourceNames`. Startup validation now runs the same validator, and its messages are unchanged.

- [#366](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/366) [`a30e309`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/a30e3094a6bde99710fc3eaac161c1e47db4998c) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.AsyncApi.LikeC4`, a new package that generates a [LikeC4](https://likec4.dev) architecture model from AsyncAPI 2.x and 3.x documents (JSON or YAML). Every document becomes an `asyncapiService` element and every channel an `asyncapiChannel` element, one per address across all documents, so a service sending to an address and another receiving from it meet at one channel. A `send` operation is a relationship from the service to the channel, a `receive` one from the channel to the service, and each sender and receiver of the same messages are joined by an `asyncapiFlow`. The model has a view of the services and channels, one of the service flows, and one per service. Elements carry `asyncapi`, `asyncapiChannel` and `asyncapiOperation` metadata, and the generated file is meant to be extended from a file of your own (`extend <id> { … }`). The CLI gets a `dotnet asyncapi likec4 --source [name=]<path|url> --output <file.c4>` command.

- [#367](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/367) [`614a49e`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/614a49e4dbd431bff839964d9c6947a3ff49739e) Thanks [@bielu](https://github.com/bielu)! - `Bielu.AspNetCore.AsyncApi.LikeC4` draws Arazzo workflows as LikeC4 dynamic views (sequence variant). `AsyncApiLikeC4Generator.Generate(sources, workflows)` takes `ArazzoLikeC4Source` documents (1.0.x or 1.1.x, JSON or YAML), and `dotnet asyncapi likec4` gets `--arazzo [name=]<path|url>`. A step on an operation or channel of a source description that is one of the AsyncAPI documents (by name, or by its URL being the document's link) is an arrow to or from that channel's element; other source descriptions become `arazzoSource` elements, and a step invoking a workflow opens that workflow's view (`navigateTo`). Steps start at the client, or at the `x-actor` the step or workflow names, titled by the document's `x-actors` registry, as in the Scalar Arazzo plugin's sequence view.

- [#368](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/368) [`8ae05db`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/8ae05dbdf3ffe78841ac977811dc42a9da5252ea) Thanks [@bielu](https://github.com/bielu)! - Check a hand-written LikeC4 model against the AsyncAPI documents it describes. `LikeC4ModelChecker.Check(model, sources)` (in `Bielu.AspNetCore.AsyncApi.LikeC4`) reads the model as `likec4 export json` writes it, maps its elements to documents and channels through `asyncapi` and `asyncapiChannel` metadata (an element nested in a mapped one counts as it), and reports relationships with no operation behind them, operations on modelled channels and flows between modelled services that the model does not draw, and metadata naming nothing; a document no element stands for is a warning. The CLI gets `dotnet asyncapi likec4 check --model <likec4.json> --source [name=]<path|url> [--strict] [--format text|json]`.

- [#377](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/377) [`33009c4`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/33009c4e401373128d0ff24532db01ab8c6d5966) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.LikeC4.Scalar` and `Bielu.AspNetCore.LikeC4.Scalar.Aspire`, which draw the views of a LikeC4 model in the Scalar API Reference with the `@bielu/scalar-likec4` plugin. `MapScalarLikeC4Assets()` serves the embedded bundle, `WithLikeC4()` loads it on the page, and `AddLikeC4Document("architecture", "Architecture")` adds the model `likec4 export json` wrote, served by the app as a static file (`/{documentName}.likec4.json` by default). The `.Aspire` package's `WithLikeC4()` loads the plugin module from jsDelivr, pinned to the npm version released with it, and `AddLikeC4Document` adds model sources to a Scalar.Aspire resource.

### Patch Changes

- [#381](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/381) [`4250bf9`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4250bf90847f6d92642550683f439ac1b1335f98) Thanks [@bielu](https://github.com/bielu)! - Arazzo for Scalar: the workflow and sequence diagrams draw their arrowheads from one component. No visible change.

- [#385](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/385) [`579b721`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/579b7216ee5fdb217ffe435c4a93357e5ff690ef) Thanks [@bielu](https://github.com/bielu)! - `dotnet arazzo impact` fails on an Arazzo document the reader reports errors for (for example `workflows` given as an object), instead of comparing the partial document and reporting no affected steps.

- [#356](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/356) [`da17d5f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/da17d5fed0c00a002d62445bde9fa1926131203e) Thanks [@bielu](https://github.com/bielu)! - A source description now finds its document when Scalar loaded that document from a different URL than the one the source names, as long as the document's `$self` (OpenAPI 3.2's canonical URI) is that URL. Behind a proxy or service discovery, for example Scalar in .NET Aspire loading `https://authservice/openapi/v1.json` while the Arazzo source names `https://localhost:7430/openapi/v1.json`, the source showed "Not loaded" and its steps did not resolve. A relative `$self` is resolved against where the document was loaded from.

- [#364](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/364) [`177c1fc`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/177c1fc02e7d4b9a9f2df72cd6ca5307ca3c393c) Thanks [@bielu](https://github.com/bielu)! - The `BASYNC005` analyzer now reports `IntPtr` and `UIntPtr` used as a message payload, message headers or channel parameter type. It compared the type's display name with `"System.IntPtr"`, but since C# 11 these are the same types as `nint` and `nuint` and display as such, so they were never reported.

- [#359](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/359) [`bfb63bf`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bfb63bff655bb2893fb124eb2ec45289af8a5ea9) Thanks [@bielu](https://github.com/bielu)! - `dotnet asyncapi getdocument` now reports "--assembly requires a value." (and the same for its other options) and exits with code 1 when an option is the last argument, instead of crashing with an `IndexOutOfRangeException`.

- [#387](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/387) [`9ce03e2`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9ce03e22d666955a8007d3de95d1f81ae7ceb79f) Thanks [@bielu](https://github.com/bielu)! - `dotnet asyncapi likec4 check` warns about each channel or operation it leaves out because its `$ref` points at another file or at nothing, and tells you to bundle the document. `--strict` makes that an error, so a model missing a relationship for such an operation no longer passes.

- [#386](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/386) [`2d19b35`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/2d19b35ad332d96db981b28b6920519826119d48) Thanks [@bielu](https://github.com/bielu)! - An OpenAPI Path Item with a local `$ref` keeps the operations defined beside it: `OpenApiJsonSourceResolver` (and so `dotnet arazzo validate --source` and `impact`) resolves both the referenced and the adjacent operations, instead of only the ones the `$ref` target holds.

- [#378](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/378) [`bdbd5d8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bdbd5d8bd513b9fdcde2de88ed0cb54c493a2363) Thanks [@bielu](https://github.com/bielu)! - The workflow overview and LikeC4's views are drawn in one shared canvas, from the private `@bielu/scalar-graph` package. The Arazzo overview looks and behaves as before. LikeC4's views can now be panned (drag, arrow keys) and zoomed (wheel, `+`/`-`), and reset with a double-click, `0` or a **Reset view** button, which replaces the **Actual size** toggle; a view still shrinks to the page's width, never below 70 %. Each view can be downloaded as SVG or PNG.

- [#373](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/373) [`cd90e6d`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/cd90e6d46f74216bd6593d527270901a0819b4d4) Thanks [@bielu](https://github.com/bielu)! - The Arazzo and LikeC4 Scalar plugins now draw edge paths and arrowheads, fit text, pan and zoom, and export diagrams with one shared implementation, the private `@bielu/scalar-graph` package, instead of a copy each. No change to what the plugins render.

- [#379](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/379) [`214a84c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/214a84c58de7b4efeaab78dfe7d4c6898886aee6) Thanks [@bielu](https://github.com/bielu)! - Both plugins' sequence views now lay out to one model, `SequenceLayout` from the private `@bielu/scalar-graph` package: Arazzo's layout moves out of its view into a unit-tested `layoutSequence`, and LikeC4's `sequenceDiagram` returns the same shape. Both views draw exactly what they drew before.

- [#371](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/371) [`e74dd36`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e74dd36ef32e63291e125800ded337d8671f2103) Thanks [@bielu](https://github.com/bielu)! - The Arazzo and LikeC4 Scalar plugins now share their build setup, document-type plugin factory and Markdown rendering through the private `@bielu/scalar-core` package instead of keeping a copy each. Each package builds its three bundles from one `vite.config.ts` (`vite build --mode module` / `--mode library`). No change to what the plugins render or export.

- [#374](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/374) [`6639a96`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6639a96a2e96dcd58eef5cfb7ac21f91d69833ac) Thanks [@bielu](https://github.com/bielu)! - The Arazzo and LikeC4 Scalar plugins now take their shared document layout (page width and padding, title, kicker, muted text, Markdown, section headings) from one stylesheet in the private `@bielu/scalar-core` package, as Tailwind utilities each plugin applies in its own selectors. The compiled styles are the same.

- [#372](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/372) [`b7a3a74`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b7a3a74a5a5307cfa9520e2c8ffbb50a653a9f14) Thanks [@bielu](https://github.com/bielu)! - `Bielu.AspNetCore.Arazzo.Scalar` and `Bielu.AspNetCore.Arazzo.Scalar.Aspire` now validate their view options and pass them to the plugin through a new internal package, `Bielu.AspNetCore.Scalar.Plugins.Shared`, which the LikeC4 Scalar packages will share. No change to their public API or behaviour.

- [#325](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/325) [`373db6a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/373db6add35b61818b47fd24c13aba5c0640662a) Thanks [@bielu](https://github.com/bielu)! - `Bielu.AspNetCore.AsyncApi.Wolverine` now supports WolverineFx 7 as well as WolverineFx 6. WolverineFx 7 is still a prerelease. The package still depends on WolverineFx 6.41.0 or newer, and CI tests the same package on 6.41.0 and 7.0.0-rc.1 for `net10.0` and `net11.0`. A listener's reply now comes from the handlers Wolverine runs for that listener. If a handler is bound to the listener (a sticky handler), its returned messages are used. Otherwise the handlers bound to no endpoint are used. Before, two handlers bound to different listeners for the same message gave no reply on Wolverine 6, and on Wolverine 7 they threw `AmbiguousHandlerChainException` when the document was generated. A listener that only relays its message to handlers on local queues has no reply.

- [#388](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/388) [`33f6184`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/33f618460445491ea855bc48cefc0f02da1d8092) Thanks [@bielu](https://github.com/bielu)! - The CloudEvents envelope `DescribeCloudEvents()` documents for Wolverine now declares `tracestate`, which Wolverine's `CloudEventsMapper` writes on every event alongside `traceparent`. A publish/consume test against a Kafka 4 broker now checks the topic, the CloudEvents attributes and the payload Wolverine sends with `InteropWithCloudEvents()` against the generated document, on WolverineFx 6 and 7.

- [#361](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/361) [`ce2dd08`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/ce2dd08c2857ff4c9bb1b6e5caab5bab986e6ce3) Thanks [@bielu](https://github.com/bielu)! - XML documentation comments now describe generic payload types and their members. A payload such as `Envelope<Order>` used to get no description, nor did its properties, because the XML documentation id was built from the constructed type (`Envelope{Order}`), while the compiler documents a generic type once, under its definition (``Envelope`1``). An open generic type also had its arity written twice, and a multi-dimensional array parameter was written as `[,]` instead of `[0:,0:]`.

## [3.3.0] - 2026-11-24

### Minor Changes

- [#335](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/335) [`a06e446`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/a06e44633093f97db78df9ca325b670c92c7a29b) Thanks [@bielu](https://github.com/bielu)! - New analyzer BARAZZO009 warns when a `Channel(...)` step into a self-wired AsyncAPI source (`AddAsyncApiSource`) names a channel that no `[Channel]` attribute in the project or its references declares. A renamed or removed channel now fails the build rather than startup. Channel keys follow the AsyncAPI generator, so `[Channel("orders/{id}")]` is keyed `ordersid`, and a step written with the declared name is told which key to use. For a channel created at runtime, such as by Wolverine routing or a document transformer, the new `ArazzoStepBuilder.Channel(sourceName, channelName, action, dynamic)` overload with `dynamic: true` tells the analyzer to skip the step. The generated step is the same either way. The rule also stays quiet in projects that call `AddWolverine()`.

- [#339](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/339) [`328f0b5`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/328f0b5da0346364cb12524e083c7db5cc9eddc8) Thanks [@bielu](https://github.com/bielu)! - The Arazzo Sequence view can draw the calls services make to each other. Arazzo has no field for who makes a step's call (its runner makes them all), so a new opt-in option, `ActorExtension` (`actorExtension` in npm and on the plugin URL), names a specification extension such as `x-actor` on a step or a workflow. Its value is a source description's name, which puts the call on that source's lane, or any other name, which gets a lane of its own. The step's request, message or workflow call then starts from that lane, and the response or delivered message goes back to it. A lane calling itself is drawn as a loop, and the client's lane is left out when no step is the client's. `ScalarArazzoOptions.ActorExtension` and `ScalarArazzoAspireOptions.ActorExtension` are new.

  A second option, `ActorsExtension` (`actorsExtension`), names a document-level actor registry such as `x-actors`: actor name → `{ title, description, client }`. The lanes it lists are titled after it, with the description in their tooltip, and come first in its order; the entry with `client: true` renames the client's lane, and its steps are the client's. `ScalarArazzoOptions.ActorsExtension` and `ScalarArazzoAspireOptions.ActorsExtension` are new.

- [#341](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/341) [`762133f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/762133f68fa68389f8118977fba62d9bec4ce978) Thanks [@bielu](https://github.com/bielu)! - The Arazzo Sequence view draws the ways a step can end as a UML `alt` fragment instead of noting its failure paths under the arrow: the success path first (`[201]` and its response), then each conditional success action and each reachable failure action under its condition (`[400]`, `[if …]`, `[otherwise]`), with the response or message it ends on and where it leads (`rejected: end`, `→ create`, `retry after 2 s × 3`). The request stays above the `alt`, since every way starts with it.

- [#340](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/340) [`dd7f723`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/dd7f723569ff5a01d79165a0c860c905e38fe5a6) Thanks [@bielu](https://github.com/bielu)! - The Arazzo Sequence view frames steps that run at the same time in a UML `par` fragment, with a dashed line between the branches: consecutive steps of a workflow that uses `dependsOn`, none of which waits on another (by `dependsOn` or by reading its outputs). Stages can be branches of a `par`, and a stage's own steps can run in parallel inside its band; nested frames are inset so every edge shows.

- [#338](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/338) [`bffa3db`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bffa3dbea6e74fc6d0c34d349c1d0689eeff7e50) Thanks [@bielu](https://github.com/bielu)! - The Arazzo Sequence view draws a step that invokes a workflow as a stage: the invoked workflow's own requests, responses and messages, in place, on a band numbered in run order and titled with the workflow's summary, instead of one arrow into a workflow lane. A workflow composed of others now reads as its stages, with every service they call in its own lane. Stages go one level deep, as the step list shows nested workflows; a workflow that is not loaded, or has no steps, is still a call into its lane.

### Patch Changes

- [#337](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/337) [`81fee5c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/81fee5c62873dbdbec141013af3a496afe1dcdfe) Thanks [@bielu](https://github.com/bielu)! - The Arazzo workflow overview reorders its rows when their arrows would cross, as in the Data flow view of a workflow whose steps take values from both a step and another workflow. The order the steps are walked in still decides the layout wherever no arrow crosses, so diagrams without crossings don't change; small diagrams try every order of their rows, and bigger ones fall back to barycenter sweeps.

- [#331](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/331) [`899554c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/899554cc0100f509a539475370777ebed76a47b4) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view's badges (a step's dependencies, timeout and correlation ID, response handling, criterion types, action summaries) are Scalar's own `Badge` from `@scalar/blocks`, the pill Scalar's API reference uses. A response the step's success criteria check is marked in solid green, the way Scalar colours an OpenAPI operation's `x-badges`, instead of a green border.

- [#349](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/349) [`56ca3ab`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/56ca3abae1cebd7364fa92a22e577944eecf3d6d) Thanks [@bielu](https://github.com/bielu)! - The Sequence view labels an `alt` operand with just its status code (`[409]`) only when the action's criteria are a single `$statusCode == 409`. An action that also checks something else, such as a retry on `409` **and** `$response.body#/retryable == true`, now shows every condition it checks, joined with `&&`, rather than `[409]`, which claimed every conflict was retried. Failure notes read `if:` for such actions, and a guard too long for the diagram shows in full on hover.

- [#347](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/347) [`32a6c34`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/32a6c342a72b6979624a4fc59490b8a0f333f37c) Thanks [@bielu](https://github.com/bielu)! - The Sequence view keeps two services apart when an expanded workflow from another Arazzo document calls its source by the same name as the parent does. A lane was keyed by the source name alone, so the parent's `api` (the shop) and the invoked document's `api` (billing) shared one lane, titled after whichever came first. Another document's source now shares a lane with the parent's only when both point at the same URL.

- [#348](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/348) [`a3c0320`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/a3c032079dbda4916b98fec6291c479f2ee3d931) Thanks [@bielu](https://github.com/bielu)! - The Sequence view no longer hides how a step that invokes a workflow can end once that workflow is expanded. A conditional `onSuccess` action such as `alreadyPaid`, or a failure action, was framed in an `alt` on the call while the invoked workflow's document was loading, and disappeared when the stage replaced the call. The stage's `alt` is now drawn right after its band, as the workflow returning to the invoking step's lane, with the same operands in both states.

- [#351](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/351) [`89fa9cb`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/89fa9cbb4cec7bbf2616c36176e88551fd98fdf4) Thanks [@bielu](https://github.com/bielu)! - Ordering a dense diagram's rows to uncross its arrows no longer stalls the page. Each attempted swap of two neighbouring boxes recounted every pair of arrows in the diagram; it now scores only the arrows of the two boxes it swaps, and the sweeps stop once a pass down and back up ends where it started. Two fully connected rows of 35 boxes took about 6 to 10 seconds and now take a few milliseconds, with the same result as before for every diagram.

- [#330](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/330) [`c2c4b60`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c2c4b60c3d43c9f0114a74c4f43d25dfd1a914b9) Thanks [@bielu](https://github.com/bielu)! - The Arazzo overview's view tabs are styled with Tailwind utilities in their template, the way Scalar writes its own components, instead of `@apply` rules in the plugin's stylesheet. The rules the expanded workflow's tab bar used to reach into the tabs with are now a `placement` of the component. Nothing changes on screen: screenshots of the tabs, inline, focused and in the expanded workflow, are identical before and after.

- [#346](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/346) [`e5346fb`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e5346fb9d72536b5342c5852289b2c3eacb7f228) Thanks [@bielu](https://github.com/bielu)! - BARAZZO009 now checks a `Channel` step against the AsyncAPI document its source is bound to, using the channels runtime discovery puts there. The source name is resolved in the step's own Arazzo document, so a name that one document self-wires and another points at a partner's URL no longer warns on the partner's valid channels. A `[Channel]` on a type without `[AsyncApi]`, on a non-public method, or on an `[AsyncApi("v2")]` type for a source bound to `v1` no longer satisfies the check, because none of them reaches that document. The message now names the AsyncAPI document.

## [3.2.0] - 2026-11-22

### Minor Changes

- [#294](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/294) [`1c916ed`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1c916ed99c0f220a7d3e2997c077a303e82c2b58) Thanks [@bielu](https://github.com/bielu)! - Bielu.AspNetCore.Arazzo: add `IArazzoSourceDocumentProvider`, the seam that supplies the document behind a self-wired source, and `ArazzoOptions.AddSelfWiredSource(...)` to self-wire a source against any provider's document. The `openapi` and `asyncapi` lookups behind `AddOpenApiSource`/`AddAsyncApiSource` are now the two built-in providers; providers for one type are asked newest first, so an app can validate steps against, for example, a partner's OpenAPI description shipped with it. A self-wired source whose type has no provider is now a startup validation error instead of an `InvalidOperationException`.

- [#295](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/295) [`a16a216`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/a16a216ae4d87aedf691381c7d41ec14508d00b8) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.AsyncApi.OpenApiSchema`, a new package that describes message payloads as OpenAPI 3.0 Schema Objects. `AsyncApiOptions.AddOpenApiSchemaPayloads()` replaces the JSON Schema payload of every message with `schemaFormat: application/vnd.oai.openapi;version=3.0.0`, converted from the generated JSON Schema: a type that includes `null` becomes `nullable: true`, several types become an `anyOf` (with an `enum: [null]` branch when one is `null`), numeric `exclusiveMinimum`/`exclusiveMaximum` become a bound with a boolean flag, `const` becomes a one-value `enum` (intersected with any `enum`), `examples` becomes `example`, and the `discriminator` property name becomes a Discriminator Object. Keywords OpenAPI 3.0 lacks are dropped. Referenced component schemas are written inline, and a recursive reference points at an OpenAPI copy of the component, `components/schemas/<name>.openapi`, declared with the OpenAPI `schemaFormat`. Extensions on the payload wrapper are kept. Headers and payloads already in another schema format are left alone. `ForMessages` limits which messages are converted.

- [#316](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/316) [`42117d8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/42117d86d96d3ed6c34123e8ea7ffdc5e92aec68) Thanks [@bielu](https://github.com/bielu)! - In the Arazzo workflow overview's Data flow view in Scalar, an arrow's label opens what flows along it, by pointer, Enter or Space. For each value the dialog shows the expression it is set from (`$response.body#/id`, or a Selector Object's context and JSONPath), where that is (the 201 response body of `POST /orders`, a message payload, the workflow's inputs), where the receiving step or the workflow's outputs use it (`query parameter order`, `correlation`), its schema as the loaded OpenAPI or AsyncAPI document describes it (type, format, bounds, nested properties), and a link to where that schema is defined: the named schema's page in Scalar, else the operation or channel, or the input's row.

- [#303](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/303) [`de59682`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/de59682e31a3015ba908658fbc587d14cc727186) Thanks [@bielu](https://github.com/bielu)! - The Arazzo workflow overview in Scalar has a Data flow view (Technical | Data flow, with Pages when the document describes its pages): the workflow's inputs, its steps, other workflows whose outputs it reads and its own outputs, with an arrow from where each value comes from to every step or output that reads it, named on the arrow. A receiving step's `correlationId` now counts as reading the value it is matched on, in the step's "Used by" lists and the diagnostics as well. The choice of view is remembered in the browser.

- [#301](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/301) [`770ceb0`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/770ceb0898d5398d814a1f8df2dd20f599faa444) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view in Scalar lists problems it can find against the loaded OpenAPI and AsyncAPI documents, under the document's header ("1 error · 3 warnings"), at the top of each step, beside its heading and on its box in the overview. Errors: a target the loaded sources don't declare, a source description, workflow or step that doesn't exist (in a target, `goto`, `dependsOn` or Runtime Expression), a required path parameter that isn't passed, a duplicate `stepId`. Warnings: a parameter the operation doesn't declare, a required query parameter that isn't passed, a status the criteria check that the operation doesn't return, a step depending on one whose success always ends the workflow, and an expression reading a step that doesn't run first or a step sending its own output.

- [#302](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/302) [`ee4d288`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/ee4d2882b56f9c26c6283925405c25c6875354d1) Thanks [@bielu](https://github.com/bielu)! - The Arazzo workflow overview in Scalar can be exported, from a download button beside its expand button (inline and full window): as an SVG or a PNG of the overview as shown, expanded workflows and theme included, or copied as a Mermaid `flowchart TD` (a `.mmd` download when the clipboard isn't available) to paste into Markdown that renders Mermaid.

- [#304](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/304) [`6894a27`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6894a271e89c0f4cf4a4aae5b554d9911376cf48) Thanks [@bielu](https://github.com/bielu)! - Each workflow in the Arazzo view in Scalar offers an Example input under its inputs: a JSON object made from the inputs schema, with a copy button. It uses the schema's `example`, `examples`, `const`, `default` or `enum` where there is one, otherwise a value of its type (samples for known string formats, the minimum for numbers, the number for a .NET number also read from a string), following `$ref`s into the schema and `components.inputs`. Arrays hold as many items as `minItems` asks for, within `maxItems`, and the example (authored or made up) is checked against the schema: one that does not satisfy it is marked **Needs edits** rather than offered as ready to copy. The check applies a `$ref`'s schema together with the keywords next to it, follows chains of references and pointers into arrays (`#/…/oneOf/0`), honours `true`/`false` schemas, and compares objects regardless of property order. The example is made while the workflow renders, so it is bounded: at most 1000 values, strings of at most 1000 characters and about 100,000 characters of JSON, authored values and property names counted by their size, escapes included (a schema asking for more gets a shorter example marked **Needs edits**), and a `pattern` is only run when its worst-case backtracking on that value is bounded and small (estimated from its repeats, optional parts and alternatives against the value's length); a repeated group with a choice inside it, such as `(a*)*` or `(a?){30}`, or a backreference is never run.

- [#297](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/297) [`0155a42`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/0155a425ad530e19b9062dbc32bce6166a4e5863) Thanks [@bielu](https://github.com/bielu)! - Runtime Expressions in the Arazzo view in Scalar link to what they read. `$inputs.<name>`, `$steps.<id>.outputs.<name>`, `$workflows.<id>.outputs.<name>` and `$components.<kind>.<name>` go to the workflow input, step output, workflow output or component row, opening a collapsed step first and highlighting the row, wherever they appear: parameters, request bodies (including `{$inputs.token}` embedded in a string), replacements, criteria, actions, outputs and `correlationId`. An expression naming an input, step, output, workflow, component or source description the document doesn't declare is underlined in red, with the reason in its tooltip. Each step output and workflow output lists what reads it ("Used by …"), and a parameter resolved from a component says which one. The ArazzoScalar example's `status` step now declares the `sku` output its `cancelled` action reads.

- [#299](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/299) [`4ad4606`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4ad4606c8fd0b569c0aa83250f836e16d47c2e32) Thanks [@bielu](https://github.com/bielu)! - The Arazzo workflow overview in Scalar is easier to read. Each step's box says what the step does on a second line: `POST /orders`, or for an AsyncAPI step whether it publishes or waits for a message, on which channel and for how long (`← receives paymentCompleted · 1 min`), with the correlation it waits for in the tooltip. An end node (Success, Failed or a named end) is drawn once per step that leads to it, right under that step, so steps side by side that share Success and Failed no longer cross each other's arrows; the graph keeps one node per outcome, only the drawing changes. The full-window view takes almost the whole window, and a graph too tall to fit at a readable size is drawn a little larger than its natural size from the top, to be panned, instead of being shrunk until its text can't be read. The ArazzoScalar field-reference fixture no longer ends its workflow after the first step: `create` doesn't take the unconditional `done` action and the workflow-level `notify` action has criteria, so `create` → `confirmed` → `read` runs as a flow. Page titles in the Pages view are drawn over the arrows, so an arrow into a page passes behind its title rather than through the text, and the arrow on to the next step after a step succeeds no longer repeats its success criteria (`$statusCode == 201`) in the Pages view.

- [#298](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/298) [`e969dee`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e969deea9da696f25dd21aaa48da28886cac580c) Thanks [@bielu](https://github.com/bielu)! - An OpenAPI step in the Arazzo view in Scalar shows what its operation accepts and returns, as AsyncAPI steps already show their message: the request body schema (in the media type the step sends, the others named) and each response by status, with its schema, example and headers. The response the step's success criteria check for (`$statusCode == 201`) is marked "Success criteria", and responses an action's criteria check are marked with the action's name. Swagger 2.0 body parameters and response schemas are read as well. The ArazzoScalar example's order endpoints now declare the 201, 400, 404 and 410 responses its workflows check for.

- [#305](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/305) [`6397e6d`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6397e6d282d778610c95a3fad29aa7a6f06f15d2) Thanks [@bielu](https://github.com/bielu)! - The Arazzo workflow overview in Scalar has a Sequence view: a lane for the client running the workflow, one per source description it talks to and one per workflow it invokes, with each step's request and expected response, the messages it publishes or waits for (with timeout and correlation) and its workflow calls, top to bottom in run order. Only the steps a successful run reaches are drawn: an unconditional `end` stops it and a `goto` jumps, and steps are drawn in the order the run reaches them (a `goto` back to an earlier step draws it after the step that jumps; where a step can go more than one way, the run in which no conditional action applies comes first, then each conditional `goto` in turn). The run order is the one the diagnostics check against, with the steps whose outputs a step reads counted as its prerequisites. Failure paths are noted under each step's arrows, and a step's name opens the step (by pointer, Enter or Space, closing the full-window view and moving focus to the step). On a narrow screen the diagram scrolls sideways rather than shrinking its labels below a readable size.

### Patch Changes

- [#329](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/329) [`7a9fd33`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7a9fd33cd1667f0db3edb77400c39b8a978b6dad) Thanks [@bielu](https://github.com/bielu)! - The Arazzo plugin trims a sentence-ending `.` or `#` from a Runtime Expression in linear time. It used `/[.#]+$/`, which took quadratic time on an expression holding a long run of them (about 4 s for 100,000), as CodeQL's `js/polynomial-redos` flagged.

- [#320](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/320) [`6b27f74`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6b27f74c3ac46170d8438529e940c0c7d5f6a901) Thanks [@bielu](https://github.com/bielu)! - The Arazzo workflow overview's export menu is Scalar's own `ScalarDropdown` (from `@scalar/components` 0.35.1), so it looks and behaves like Scalar's menus: arrow keys move through the items, Enter or Space picks one, and Escape, Tab or a click outside closes it. The plugin bundle grows from 344 KB to 413 KB (minified).

- [#322](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/322) [`df4e1cf`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/df4e1cf593290a46e9d9428e405f6ed76770a23c) Thanks [@bielu](https://github.com/bielu)! - The expanded Arazzo workflow overview opens in Scalar's own `ScalarModal` (from `@scalar/components` 0.35.1) instead of a native `<dialog>`, so it uses Scalar's modal frame, backdrop and fade-in. Escape, the close button and a click on the backdrop close it, and focus returns to the Expand button. The modal and Headless UI add about 175 KB to the minified plugin bundle (416 KB → 592 KB). The Data flow view's "What flows" dialog, opened from the expanded overview, moves into the modal while it is open, so clicking in it or pressing Escape closes only that dialog.

- [#322](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/322) [`a6e6402`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/a6e6402ff1feb1f5a5b12ab1fa7f67872cb2d146) Thanks [@bielu](https://github.com/bielu)! - The Arazzo step's styles are written as Tailwind utilities in its template, the way Scalar writes its own components, instead of `@apply` rules in the plugin's stylesheet. Its `ba-*` classes stay as hooks. Nothing changes on screen: the computed styles of every element in the field-reference and generated example documents are identical before and after.

- [#322](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/322) [`8b18b57`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/8b18b57f82ca587c5f99630f1e15504fd5b38b9e) Thanks [@bielu](https://github.com/bielu)! - The Arazzo workflow's own styles (its header, the steps-and-overview layout, the overview card, the expanded overview and the "What flows" dialog) are written as Tailwind utilities in its template, as the step's already are. Nothing changes on screen: the computed styles of every element are identical before and after, at a wide and a narrow width.

- [#313](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/313) [`15f139a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/15f139a90eedcf4087902c1613f182a344760df5) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view's styles use Scalar's Tailwind utilities through `@apply` for the colours, fonts, borders, radii and spacing a utility reproduces exactly. The page renders exactly as before.

- [#312](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/312) [`16ec8cf`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/16ec8cf64560dca884e18d5f6487de95b7dfce5b) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view's styles move out of `ArazzoDocument.vue` into one file per topic under `src/styles/`, compiled by Tailwind CSS on Scalar's own theme like the console plugins. The page renders exactly as before.

- [#308](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/308) [`5f68d7a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5f68d7aae05d6d04077de35b9880371e0ed044be) Thanks [@bielu](https://github.com/bielu)! - An AsyncAPI step in the Arazzo view in Scalar shows a message payload whose schema is written as text, such as the `.proto` source `Bielu.AspNetCore.AsyncApi.Protobuf` produces, as its format and source in a code block. The step used to show only the message name. JSON Schema payloads are still listed as properties.

- [#324](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/324) [`4df58c1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4df58c14c6142d56ea95c1ef4ba3ebc4ab533c83) Thanks [@bielu](https://github.com/bielu)! - The Arazzo workflow overview in Scalar offers its views (Technical, Data flow, Sequence and Pages) as tabs on a row of their own, under the overview's title and its export and expand buttons, sharing the overview's width. With four views, the buttons squeezed between the title and the actions had wrapped both the title and "Data flow" onto two lines. In the full-window view the tabs sit on a bar under the title with the legend on its right, rather than among the actions. A tab's focus ring is drawn inside it, so the strip, which scrolls sideways when too narrow, no longer clips it. The tabs follow the WAI-ARIA tabs pattern: screen readers announce them as tabs of the panel they show, only the selected tab is in the Tab order, and the Left and Right arrow keys, Home and End move between them.

- [#307](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/307) [`9dad1f1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9dad1f13ebb73ff36770f996dd4e41f7a7b7e27c) Thanks [@bielu](https://github.com/bielu)! - The broker console in Scalar is styled with Tailwind CSS on Scalar's own theme (`@scalar/themes`), the stack Scalar's own UI uses. It now takes its colours, type scale, code font and spacing from the active Scalar theme.

- [#306](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/306) [`1de811a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1de811aa3f19c62c3b5d2f95e2dc65a6de9e3f44) Thanks [@bielu](https://github.com/bielu)! - The broker console's log entries show their direction marker again: a green bar for received messages, blue for published and red for system notes. A more specific rule had made every marker transparent. The markers, the broker console's error text and the SignalR console's "connected" pill now use Scalar's `--scalar-color-*` variables instead of fixed hex colours, so they follow the active Scalar theme and dark mode.

- [#317](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/317) [`34d4a41`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/34d4a41d4d343590ae048777e2fa8e73c33f7496) Thanks [@bielu](https://github.com/bielu)! - The broker, gRPC and SignalR consoles now use Scalar's own `ScalarButton`, `ScalarTextInput` and `ScalarTextArea` (from `@scalar/components` 0.35.1, the version `@scalar/api-reference` 1.80.0 ships), so their buttons, text fields and JSON editors look and behave like the ones in Scalar's API client. The editors grow with their content instead of showing a resize handle. Selects stay native, drawn to match the text fields. The broker console's controls, unstyled until now, get the same look. The components and their styles add about 60 KB to each minified console bundle (the broker's grows from 96 KB to 158 KB).

- [#311](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/311) [`4b890c9`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4b890c9a2b6ad26df8d3e16cb06c07a877767a10) Thanks [@bielu](https://github.com/bielu)! - The gRPC console in Scalar is styled with Tailwind CSS on Scalar's own theme, using the `bielu-*` utilities it shares with the SignalR console, so its colours, type scale and spacing come from the active Scalar theme. The sample request shown for a method that can't be called from the browser gets the grey left border it was meant to have; a later rule had made it green, like a successful call's result.

- [#310](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/310) [`62605d2`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/62605d2c5acf7c9fd84df87674e62a6716588000) Thanks [@bielu](https://github.com/bielu)! - The SignalR console in Scalar is styled with Tailwind CSS on Scalar's own theme, like the broker console, so its colours, type scale and spacing come from the active Scalar theme. Sample payloads under "Events" get the grey left border they were meant to have; a later rule had made them green, like a successful call's result. The cards, inputs, buttons, method tags, pills, results and message log it shares with the gRPC console are now `bielu-*` utilities in `@bielu/scalar-core`.

## [3.1.1] - 2026-11-18

### Patch Changes

- [#289](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/289) [`24d4db5`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/24d4db51238e54bf2269ef466767a36cf5dba3a9) Thanks [@bielu](https://github.com/bielu)! - Synchronize public API baselines for generated Scalar CDN URLs during release versioning, preventing npm plugin version bumps from breaking the NuGet build.

- [#287](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/287) [`bbe3dc0`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bbe3dc056628c27e4ae8253698e1bd9996309d53) Thanks [@bielu](https://github.com/bielu)! - Update all five dotnet new templates to reference Bielu libraries 3.1.0, including the API, worker and contracts projects in asyncapi-sln.

## [3.1.0] - 2026-11-18

### Minor Changes

- [#274](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/274) [`4c83610`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4c83610a795acc581b2a85522dd856d35344abdb) Thanks [@bielu](https://github.com/bielu)! - New package `Bielu.AspNetCore.Arazzo.Scalar.Aspire` renders Arazzo workflows in a .NET Aspire AppHost's Scalar resource. `WithArazzo()` loads the `@bielu/scalar-arazzo` plugin (pinned on jsDelivr) through Scalar's `PluginUrls`, and `AddArazzoDocument()` adds the documents `MapArazzo()` serves as sources of an API reference, next to its OpenAPI and AsyncAPI documents.

- [#280](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/280) [`fdde550`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/fdde550627aa82d3392cca2226a3e908885f281a) Thanks [@bielu](https://github.com/bielu)! - `Bielu.AspNetCore.Arazzo.Scalar.Aspire` gets `WithArazzoOptions(arazzo => …)`, which sets the Arazzo view's `EndLabelExtension`, `PagesExtension`, `PageExtension` and `LabelExtension` on a Scalar.Aspire resource by adding them to the plugin module's URL, keeping a custom URL's other query parameters and fragment. Every input path now accepts the same extension names, `x-` followed by a name: .NET rejects a bare `x-`, and the npm options, the page global and the module URL drop a non-extension `endLabelExtension` as they already did for the Pages options.

- [#284](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/284) [`35f8d57`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/35f8d57a1c83747f2d388353b1aedb6f90047c97) Thanks [@bielu](https://github.com/bielu)! - The Arazzo workflow overview expands calls into another Arazzo document. A step or action that invokes `$sourceDescriptions.<name>.<workflowId>` resolves that workflow in the Arazzo document the source names, when Scalar has loaded it, even if the calling document has a workflow with the same id. Its steps are drawn in its group and resolve in their own document: component actions, the Pages view's page registry, and step targets. The cycle check is keyed by document and workflow, so a call back into the calling document is marked as a cycle. When the document isn't loaded, the node keeps a readable `identity.signIn` label. The step details resolve the same workflow: its summary, the "Show its steps" list, and a link to it in its own document. The view keeps watching until those Arazzo documents (and the Arazzo sources they declare) have loaded, resolves relative source URLs against an authored ``, and shows a called workflow with its own document's Arazzo version, counted under its source.

- [#277](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/277) [`d4f56d2`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/d4f56d20fcf10d952c9db13d9d40e7f9005e8dc6) Thanks [@bielu](https://github.com/bielu)! - The Arazzo workflow overview in Scalar has a Pages view for readers who follow a journey screen by screen. With the new `pagesExtension`, `pageExtension` and `labelExtension` options (`ScalarArazzoOptions.PagesExtension`, `PageExtension` and `LabelExtension` in `WithArazzoOptions`), a document that describes its pages and labels its steps and actions gets a "Technical | Pages" toggle: steps are grouped into page bands, boxes and arrows read in plain language, and end nodes are named after the page they show when every arrow into them lands there; otherwise each arrow names its own page, so no outcome borrows another's destination. Page bands are centered on their steps and the layout keeps room for their titles, so a long route stays inside its workflow's box and clear of neighbouring branches; titles past 64 characters are cut, in full in the tooltip. Technical stays the default, and the choice is remembered in the browser.

- [#276](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/276) [`bbc14b8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bbc14b8c64ba2b549c9d810b0d6efd6919b7942d) Thanks [@bielu](https://github.com/bielu)! - The Arazzo workflow overview in Scalar draws workflows as nodes of their own: a step that invokes a workflow, and one node per workflow that `goto`/`retry` actions invoke, with an arrow back to the step for a `retry`. A workflow of the same document can be expanded in place to show its steps, recursively, with a guard against cycles, and a step that invokes one can list that workflow's steps inline. `end` failure actions that can be told apart get end nodes of their own, named after the action or after the value of a configurable extension (`WithArazzoOptions(arazzo => arazzo.EndLabelExtension = "x-page")`, `createArazzoPlugin({ endLabelExtension })` or `scalar-plugin.mjs?endLabelExtension=`), and the last step now leads to Success unless a success action without criteria decides otherwise, since Arazzo ends a workflow successfully after its last step. Arrows follow the actions Arazzo runs: a step's own actions plus the workflow's `successActions`/`failureActions` it does not override by name, with no arrow on to the next step (in document order or through `dependsOn`) after an action without criteria, and no branch for the actions after one, which can never run. A `retry` through another step gets an arrow back to the retrying step, and a `retry` of the step itself is a badge on its box with its limit and delay. Actions without criteria are labelled "otherwise", with the action's name in the label's tooltip. The boxes under a step are in a fixed order (failure paths left in document order, then next steps, Success rightmost), which expanding or collapsing a workflow never changes, and the toggled workflow stays under the pointer at the same zoom.

- [#280](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/280) [`81d08d1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/81d08d1ad5a545483ff19dffa5aee9c33250fd78) Thanks [@bielu](https://github.com/bielu)! - The Aspire Scalar packages (`Bielu.AspNetCore.Arazzo.Scalar.Aspire`, `Bielu.AspNetCore.AsyncApi.Scalar.SignalR.Aspire`, `Bielu.AspNetCore.AsyncApi.Scalar.Grpc.Aspire`) now depend on Scalar.Aspire 1.0.2. Its container image bundles `@scalar/api-reference` 1.81.0; the 0.15.0 image shipped 1.78.1, older than the 1.80.0 the Arazzo plugin needs, so Arazzo documents rendered as empty OpenAPI documents in the Aspire Scalar resource. A new container test checks the whole path: `WithArazzoOptions` writes the options into the module URL, the container loads that module, and the Pages view shows the configured page and labels.

### Patch Changes

- [#285](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/285) [`c8f28ab`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c8f28ab1419648985f1f9b2343880e6b554f820c) Thanks [@bielu](https://github.com/bielu)! - Keep Arazzo view options scoped to each Scalar reference and preserve fallback failure actions after a retry exhausts its limit. Verify the packed npm exports and declarations after each build.

- [#275](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/275) [`2acff94`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/2acff94079785156d379b5a45be523a430e52215) Thanks [@bielu](https://github.com/bielu)! - Arazzo startup validation no longer fails on steps that target a source added by URL alone with `AddSourceDescription` (another service's OpenAPI or AsyncAPI document), which it can't fetch at startup; it checks only steps whose source is self-wired, and still reports a step naming a source the document doesn't declare. A qualified `operationId` (`$sourceDescriptions.<name>.<operationId>`) is now resolved against the source it names, so one that targets a self-wired source no longer fails startup when it exists.

- [#286](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/286) [`213e218`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/213e218f9d43758144bfce229a318ed279c8173f) Thanks [@bielu](https://github.com/bielu)! - Resolve minimatch 11.0.9 in the Arazzo test tooling through scoped overrides, addressing GHSA-g3hv-75wg-m249 in both workspace and standalone installs.

- [#279](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/279) [`e6d6b57`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e6d6b574848a861d04cb1a3b96b68b3ef6da9979) Thanks [@bielu](https://github.com/bielu)! - `import { createArazzoPlugin } from '@bielu/scalar-arazzo'`, as the npm README shows, now works: the package root is an ES module (`dist/index.mjs`) with the named exports, instead of the `<script>`-tag IIFE, which has no exports to import. Importing it registers the Arazzo document element but leaves `window.Scalar` alone, since the importer adds the plugin. The `<script>`-tag bundle stays at `dist/plugin.js` (also the package's `unpkg`/`jsdelivr` default and `@bielu/scalar-arazzo/plugin.js`), and `dist/scalar-plugin.mjs` still serves Scalar's `pluginUrls`.

- [#281](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/281) [`689a918`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/689a91886bf02093c31d4115f4f9b447ee858d6b) Thanks [@bielu](https://github.com/bielu)! - The Arazzo document's filter also searches what the Pages view shows: workflow, step and action labels, and the titles and routes of the pages steps are on and actions land on. Every box in the workflow overview opens its step, including the steps of an expanded workflow, which open in that workflow's section even when another workflow has a step with the same id. Opening a step reveals it when the filter hides it, unfolds it, scrolls to it and moves keyboard focus to it, from the inline and the full-window overview; in the classic layout the step's workflow opens first if it is closed. The filter reads the page map once per search, and does no Pages work when no Pages option is set.

- [#272](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/272) [`12b8a68`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/12b8a68564844eb481a6a27739ab6607c3c27735) Thanks [@bielu](https://github.com/bielu)! - The `dotnet new` templates reference `Scalar.AspNetCore` 3.0.1 instead of 2.16.17. In 3.0.0 the Scalar console packages need `Scalar.AspNetCore` 3.0.1 or later, so a project generated from `asyncapi-signalr`, `asyncapi-grpc` or `asyncapi-sln` failed to restore with a package downgrade error (NU1605).

### Additional Changes

These shipped in this release but have no changeset, so they have no generated entry above.

- Keep Arazzo Scalar options local to each plugin instance and show failure fallback paths after retries exhaust their limit. Verify packed npm entry points and declarations after builds.

_Nothing yet._

## [3.0.0] - 2026-11-18

### Major Changes

- [#267](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/267) [`f72fd03`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/f72fd037272b9b2cab18daf99275d3cf77a018aa) Thanks [@bielu](https://github.com/bielu)! - Arazzo success actions support the `parameters` field Arazzo 1.1.0 added: `ArazzoSuccessAction.Parameters` is read, validated and written in JSON and YAML. Before, the reader kept the field as an extension and both writers threw on it. `ArazzoValidator` now rejects `parameters` on success and failure actions (inline and component) in a document declaring Arazzo 1.0, and rejects an `in` on an action parameter, which the spec forbids. Parameter references in success actions are checked against `components.parameters`, as failure-action references already were.

- [#249](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/249) [`088861a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/088861a1ff765e8bd2849be3bd7181ad70245a41) Thanks [@bielu](https://github.com/bielu)! - `ArazzoOptions` can now author the rest of an Arazzo document: `WithSelf` sets `$self` (Arazzo 1.1), `WithExtension` adds root `x-*` extensions, and `AddComponentInputs`, `AddComponentParameter`, `AddComponentSuccessAction` and `AddComponentFailureAction` fill `components`. Workflows and steps refer to them with `ParameterReference`, `OnSuccessReference`, `OnFailureReference` and, for a shared inputs schema, `ArazzoWorkflowBuilder.WithInputsReference`. Both builders also gain `WithExtension`. These reach the document before validation, and `ArazzoValidator` now checks that every `$components` reference and `#/components/inputs` `$ref` resolves to an entry of the right kind, validates component parameters and actions like inline ones, and rejects a `$self` that has a fragment or appears in an Arazzo 1.0 document.

  **Breaking:** documents with unresolved or mismatched `$components` references, `value` on a non-parameter reference, invalid components, or a `$self` that has a fragment or sits in a `1.0.x` document now fail validation, and with `AddArazzo` fail startup. See [Migrating to 3.0](https://apidescriptions.bielu.pl/articles/migration-to-3.0.html).

- [#247](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/247) [`4271c53`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4271c53f7237ffcb3a333b8526081407b2f87ca0) Thanks [@bielu](https://github.com/bielu)! - `ArazzoStepBuilder` can now author the rest of a step's values. `Replacement(target, value, targetSelectorType)` adds Payload Replacement Objects, kept whether it is called before or after `Payload`/`PayloadExpression`; `PayloadSelector` sets a Selector Object payload; `Parameter(ArazzoParameter)` takes a literal, expression or Selector Object value; and `Output(name, ArazzoSelector)` declares a selector output. `ArazzoValidator` now rejects literal outputs, and Selector Objects or `targetSelectorType` in a document that declares Arazzo 1.0, since both are new in 1.1.

  **Breaking:** documents that passed validation before now fail it, and with `AddArazzo` that fails startup and `dotnet getdocument`. Affected are documents with literal outputs, and `1.0.x` documents with Selector Objects or `targetSelectorType`. See [Migrating to 3.0](https://apidescriptions.bielu.pl/articles/migration-to-3.0.html).

- [#252](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/252) [`1f9ade6`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1f9ade66d664c6df8dfdfe94ba709f446a380b2e) Thanks [@bielu](https://github.com/bielu)! - `AddAsyncApiForApiVersions()` now filters each version's AsyncAPI document by API version; until now every document listed every channel. A versioned controller action or minimal API handler follows the `ApiVersionMetadata` Asp.Versioning gives its endpoint, versioning conventions included. Any other `[AsyncApi]` class or method follows its `[ApiVersion]`, `[MapToApiVersion]` and `[ApiVersionNeutral]` attributes, a method's own winning over its class's. Version-neutral and unversioned declarations stay in every document. Declarations are filtered before channels, messages, schemas and operations are built, so a channel name shared across versions only carries each version's own messages and operations. This works with the reflection-based and source-generated metadata providers, and `[AsyncApi("name")]` and `AddIncludedChannel` still apply on top.

  **Breaking:** version documents that used to list every channel now list only their version's, and unversioned controllers in apps with `AssumeDefaultVersionWhenUnspecified` appear only in the default version's document. See [Migrating to 3.0](https://apidescriptions.bielu.pl/articles/migration-to-3.0.html).

- [#258](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/258) [`17530d6`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/17530d6ca5b227b7a781cd88d6541a3a5a19054c) Thanks [@bielu](https://github.com/bielu)! - **Breaking:** `ArazzoValidator` now rejects every Arazzo 1.1 addition in a document declaring `arazzo: 1.0.x`. On top of `$self`, Selector Objects and `targetSelectorType`, that covers `asyncapi` source descriptions, the `channelPath`, `action`, `correlationId`, `timeout` and step `dependsOn` fields, the `querystring` parameter location, the `jsonpointer` criterion type and the `rfc9535` JSONPath version, as checked against the 1.0.1 specification. Such documents now fail `dotnet arazzo validate`, and with `AddArazzo` (`ArazzoOptions.Version = ArazzoVersion.V1_0`) they fail startup.

- [#262](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/262) [`d16134d`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/d16134dfb29e6a8dc65e0f7f2dae061d13401042) Thanks [@bielu](https://github.com/bielu)! - **Breaking:** `ArazzoStepAction`, `ArazzoParameterLocation`, `ArazzoSourceDescriptionType`, `ArazzoSuccessActionType` and `ArazzoFailureActionType` are now `readonly record struct`s instead of classes of `string` constants, and `ArazzoStep.Action`, `ArazzoParameter.In`, `ArazzoSourceDescription.Type`, `ArazzoSuccessAction.Type` and `ArazzoFailureAction.Type` use them. Strings convert implicitly, so assignments and `==` comparisons keep compiling. Code that reads one as a `string` now uses `.Value`, and `switch` cases on the old constants become `==` comparisons. The builders' `Channel`, `Parameter` and `AddSourceDescription` take the typed values. The BARAZZO004/BARAZZO005 analyzers recognize the static properties as well as string literals.

- [#255](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/255) [`2e5bd30`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/2e5bd30ce3dfa376a9a5146e13a91bac69854bb0) Thanks [@bielu](https://github.com/bielu)! - **Breaking:** `AsyncApiOptions.DocumentRoutePattern`, obsolete since 2.0, is removed. Nothing read it; a document's route is the pattern passed to `MapAsyncApi(pattern)`.

- [#256](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/256) [`ae0078a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/ae0078abbb111daac89707166f94cfff10497dd6) Thanks [@bielu](https://github.com/bielu)! - **Breaking:** `[PublishOperation]` and `[SubscribeOperation]`, obsolete since 2.0, are removed. Use `[ReceiveOperation]` for `[PublishOperation]` and `[SendOperation]` for `[SubscribeOperation]`; they produce the same operations.

- [#259](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/259) [`fb523dc`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/fb523dc3e046f2461c3206f43c4643973059b90e) Thanks [@bielu](https://github.com/bielu)! - **Breaking:** output names must match the spec's `^[a-zA-Z0-9.\-_]+$` key pattern. `ArazzoStepBuilder.Output` now throws `ArgumentException` for a name outside it, as `ArazzoWorkflowBuilder.Output` already did, and `ArazzoValidator` reports such names in documents it reads.

- [#257](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/257) [`5cc3b79`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5cc3b79ad5746dd139d68ee01b528b2a0351bea9) Thanks [@bielu](https://github.com/bielu)! - **Breaking:** Arazzo source resolvers are typed. `IArazzoSourceResolver` gains `DocumentType`, and the new `ArazzoSourceResolver<TDocument>` base class takes the document as its own type, checks it once, and throws a clear `ArgumentException` for a document of the wrong type instead of resolving nothing. `AsyncApiSourceResolver` and `OpenApiSourceResolver` derive from it, so their methods take an `AsyncApiDocument` or an `OpenApiDocument` rather than `object`.

### Minor Changes

- [#248](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/248) [`dce2e61`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/dce2e61acf97ef048c5e4399e29c6b309f296e9f) Thanks [@bielu](https://github.com/bielu)! - `ArazzoWorkflowBuilder` can now author a workflow's `outputs` (`Output(name, expression)` and `Output(name, ArazzoSelector)`), so later workflows can read them as `$workflows.{id}.outputs.{name}`, along with its workflow-wide `parameters` (`Parameter(name, expression, location)` and `Parameter(ArazzoParameter)`), `successActions` (`OnSuccess`) and `failureActions` (`OnFailure`). Output names are checked against the spec's `^[a-zA-Z0-9.\-_]+$` key pattern.

- [#217](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/217) [`3c1032e`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/3c1032eabe6c264f963f5b1d2c02e36e2d22cff7) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.Arazzo.Scalar`, which renders Arazzo documents in the Scalar API Reference: `AddArazzoDocument(...)` adds a `MapArazzo()` document as a Scalar source, `WithArazzo()` loads the plugin, and `MapScalarArazzoAssets()` serves it. Workflows and steps get their own sidebar entries, and each step shows the OpenAPI operation or AsyncAPI channel it calls, resolved in the documents loaded next to it. Needs `Scalar.AspNetCore` 3.0.1 or later, which bundles Scalar's plugin document types (`@scalar/api-reference` 1.80.0).

- [#211](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/211) [`e6596ac`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e6596ac3e6ee980f42b7a8d524cc6f464ad75741) Thanks [@bielu](https://github.com/bielu)! - The Scalar packages now depend on `Scalar.AspNetCore` 3.0.1 (was 2.16.17), which bundles `@scalar/api-reference` 1.80.0.
  That version adds the plugin `documentTypes` API, which renders non-OpenAPI documents such as Arazzo in the API
  Reference. Scalar 3.0 only drops the `net8.0` and `net9.0` targets, which these packages never supported, so no public
  API changes. Apps that reference `Scalar.AspNetCore` 2.x directly must move to 3.0.1 or later.

- [#263](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/263) [`0e41380`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/0e41380bc8aaafcf4404c96a86c0d2e285b6f48f) Thanks [@bielu](https://github.com/bielu)! - The Arazzo builders can now add `x-*` Specification Extensions everywhere the specification allows them: `ArazzoOptions.WithSourceDescriptionExtension` and `WithComponentsExtension`, `ArazzoStepBuilder.WithRequestBodyExtension`, and the new model-object overloads `Replacement(ArazzoPayloadReplacement)` and `SuccessCriteria(ArazzoCriterion)`, which also carry their own extensions.

- [#264](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/264) [`c3cdace`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c3cdaceae59e343d23e7fe1c5e82fc58270beec7) Thanks [@bielu](https://github.com/bielu)! - `ArazzoStepBuilder.Workflow(sourceName, workflowId)` targets a workflow of another Arazzo document, as `$sourceDescriptions.{sourceName}.{workflowId}`. The BARAZZO006 analyzer checks that its source description is declared, and BARAZZO007 no longer expects the workflow id to be defined locally.

- [#260](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/260) [`c0845b3`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c0845b397c438e234e2be5b772d07f34a16e854b) Thanks [@bielu](https://github.com/bielu)! - `ArazzoOptions.AddDocumentTransformer` registers an `IArazzoDocumentTransformer` (an instance, a type created from the application services, or a delegate) that modifies the Arazzo document's object model once it is built and before it is validated, as `AsyncApiOptions.AddDocumentTransformer` does for AsyncAPI documents. Transformers run in registration order, once per document.

- [#261](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/261) [`d048e8b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/d048e8bd372d1346f536da7bd1d756e89613e372) Thanks [@bielu](https://github.com/bielu)! - `ArazzoOptions` lines up with `AsyncApiOptions`. A document configured without `WithInfo` no longer throws "has no Info" when it is built: its `info` defaults as an AsyncAPI document's does, to the title `"{ApplicationName} | {documentName}"` and version `1.0.0` (`ArazzoDefaults.DefaultInfoVersion`). `WithDescription` sets the `info` description.

### Patch Changes

- [#268](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/268) [`0040b39`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/0040b39ec33ea60e2ee4aba6f5e2ff34c34296db) Thanks [@bielu](https://github.com/bielu)! - Each `AddArazzo` document build now works on its own copy of the configured model. Before, a document transformer that changed the document and then threw, or was cancelled, left its change in the options. The next `GetArazzoDocumentAsync` then started from that changed model, so a step a transformer appended showed up twice.

- [#270](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/270) [`9f8b05e`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9f8b05e258b51d436fdb5dc7ece295d230d61569) Thanks [@bielu](https://github.com/bielu)! - Arazzo documents built by `AddArazzo` keep the `parameters` of success actions, inline or under `components.successActions`. Each build copies the configured model, and that copy had dropped them, so they were missing from the served and build-time documents.

- [#266](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/266) [`d40ccb4`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/d40ccb424e01a08184b25ba6933035c409a1a0b9) Thanks [@bielu](https://github.com/bielu)! - `ArazzoValidator` accepts a `retry` failure action with neither `stepId` nor `workflowId`, which retries the current step as the Arazzo Specification describes. A `goto` failure action still needs a target, and an action that sets both is still rejected.

- [#213](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/213) [`748ca8e`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/748ca8e22b28deeee0ca19d4e64abead8db0b94e) Thanks [@bielu](https://github.com/bielu)! - `ArazzoWorkflowBuilder.WithInputs<TInputs>(options)` no longer throws at startup when the options have no
  `TypeInfoResolver`, as with `new JsonSerializerOptions(JsonSerializerDefaults.Web)`. It now uses a copy of them with the
  default reflection-based resolver, so a naming policy such as camelCase applies to the generated `inputs` schema. The
  options passed in are left unchanged.

- [#233](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/233) [`c87003f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c87003f3c81188a8844b714f5922a102fd699f07) Thanks [@bielu](https://github.com/bielu)! - Release the Arazzo plugin for Scalar (`@bielu/scalar-arazzo`) as stable `1.0.0`. It shows every field of Arazzo 1.0 and 1.1, which spec each step targets, links from each step to its operation or channel, AsyncAPI message payloads, collapsible steps, a workflow and step filter, and works from the keyboard and at phone width. From 1.0.0 it follows semantic versioning; the rendered markup and CSS classes are not part of its public surface.

- [#238](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/238) [`31d3554`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/31d3554b3488deb500586c7aa17ae91dfb6389d7) Thanks [@bielu](https://github.com/bielu)! - In the Arazzo view in Scalar, an AsyncAPI step now shows the message it sends or receives: the payload as a property list (references followed into the AsyncAPI document), its content type and its first example payload. Payloads in other schema formats, such as Avro, are shown as written.

- [#236](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/236) [`1a6eacd`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1a6eacda5eb4bcae806ebcffc310cbceb44e8dd2) Thanks [@bielu](https://github.com/bielu)! - Steps in the Arazzo view in Scalar can be collapsed, one at a time with the chevron beside each heading or all at once with the workflow's "Collapse steps" button. A collapsed step keeps a one-line summary of its target, and clicking a step in the overview opens it.

- [#226](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/226) [`0e8d301`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/0e8d3014e5431b944109d19642a76801b91cf572) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view in Scalar now shows the document's `$self` URL (Arazzo 1.1), its reusable `components` in a section of their own with a sidebar entry, and the `x-*` Specification Extensions of the document, source descriptions, workflows, steps, request bodies, actions and components. A workflow whose `inputs` is a `$ref` to `components.inputs` now shows that schema's properties.

- [#228](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/228) [`a40b1eb`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/a40b1ebfb76ebbc54264a9675c6a16b183f70665) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view in Scalar no longer checks for newly loaded sibling documents every second for as long as the page is open: the checks back off from 1 to 10 seconds while nothing changes, pause while the page is hidden, and stop once every source description is loaded.

- [#242](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/242) [`88b9493`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/88b949343f59ee5f3e00241b7f50b604358e3cb4) Thanks [@bielu](https://github.com/bielu)! - In the Arazzo view in Scalar, a one-line step description now reads as the step's heading, workflow and step headings have a copy-link button, and with Scalar's `classic` layout each workflow can be collapsed.

- [#246](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/246) [`fa06814`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/fa068148930a7028715808b297bc71a589a7d548) Thanks [@bielu](https://github.com/bielu)! - Polish the Arazzo view in Scalar with prominent operation and channel targets, compact spec labels, payload properties on the page surface, and consistent disclosure controls. Source versions remain visible in Sources and target tooltips.

- [#240](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/240) [`c7e46b4`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c7e46b4f575ff8923d7ea12f292da3f9bc7cd993) Thanks [@bielu](https://github.com/bielu)! - In the Arazzo view in Scalar, workflow inputs now show nested properties (objects and arrays of objects fold out) with their format, allowed values, default and bounds, instead of a flat table.

- [#225](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/225) [`8441ab3`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/8441ab3c23de1a6ef9512bd37af061337ecdd85b) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view in Scalar now lists a request body's `replacements` (target, `targetSelectorType` and value), and shows Arazzo 1.1 Selector Objects in outputs, parameters and replacements as "selector on context" with their language, instead of raw JSON.

- [#230](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/230) [`31c5d1e`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/31c5d1e5e2fe16b98adf3d293f657ab18faa8edf) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view in Scalar now copes with malformed documents (entries of the wrong type are skipped instead of breaking the page, and a part that fails to render shows a note), can be used from the keyboard (the overview diagram pans, zooms and opens steps), and stacks table rows on narrow screens instead of squeezing columns.

- [#231](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/231) [`337ec7f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/337ec7f805bbbb016e0a01306547ac58e1dcf611) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view in Scalar has a filter box that narrows the workflows and steps by id, summary, description, target or action. Scalar's own search does not index plugin documents yet.

- [#223](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/223) [`c7c1bf1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c7c1bf15c223a1e0ecbc98423eee10f94d0a3264) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view in Scalar now says which spec each step targets: a badge such as `OpenAPI 3.1.1`, `AsyncAPI 3.0.0` or `Workflow` on every step target (taken from the loaded document, or from the source description's `type` when it is not loaded), whether a channel step sends or receives, a colored marker per spec on the overview diagram with a legend, and each source description's spec, load state and step count in the header.

- [#224](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/224) [`7e72363`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7e72363c5ea340fcf05b074e31030b22c58c607b) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view in Scalar now shows the remaining step and criterion fields: a step's `timeout` and `correlationId` (Arazzo 1.1), the expression language of a criterion that is not a simple condition (`regex`, `jsonpath`, `xpath`, with its version), and the `parameters` an action passes to the workflow it starts.

- [#241](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/241) [`b334e7c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b334e7c4c11be2e5782c2e9b355608b6df699c37) Thanks [@bielu](https://github.com/bielu)! - In the Arazzo view in Scalar, each step now shows its target's description and parameters: path item and operation parameters for an OpenAPI operation (the operation's winning), and address parameters for an AsyncAPI channel.

- [#227](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/227) [`dc7089a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/dc7089a44a599b3d1a8aea94afeb94750af017b7) Thanks [@bielu](https://github.com/bielu)! - In the Arazzo view in Scalar, a step's resolved target is now a link that opens the OpenAPI operation, AsyncAPI operation or channel in its own document (Back and Forward switch documents too), or scrolls to the workflow a step invokes. Targets are named by their `operationId` or AsyncAPI name instead of the raw `{$sourceDescriptions…}` reference.

- [#243](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/243) [`1118043`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1118043120246ec2f21c1c04c3ec7542e18e3984) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view in Scalar now shows a workflow overview beside the steps: a flowchart following `dependsOn` (or document order), with labeled success and failure branches and Success/Failed end nodes. It pans, zooms, links to the steps and expands to fill the window, and follows Scalar's light and dark themes.

- [#229](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/229) [`455824b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/455824b06fcefa1b0fbc71f28c2e886461e63f2c) Thanks [@bielu](https://github.com/bielu)! - The Scalar console and Arazzo bundles (`plugin.js`) are now served with an `ETag` derived from their content. Browsers still revalidate on every page load, but get a `304 Not Modified` instead of downloading the bundle again until it changes.

- [#214](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/214) [`9bdbb42`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9bdbb42c719ddf9f18f46bb0e8b55314679fce19) Thanks [@bielu](https://github.com/bielu)! - Internal: the shared Scalar console core (`@bielu/scalar-core`) gains `installScalarPluginHook`, so a bundle can add any
  plugin to `window.Scalar.createApiReference`, not only a console view. `installScalarHook` now delegates to it, with no
  change in behavior for the SignalR, gRPC and broker consoles.

## [2.3.0] - 2026-11-15

### Minor Changes

- [#201](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/201) [`b7e59b6`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b7e59b62b748a0d153612d91b5a89176e34e36db) Thanks [@bielu](https://github.com/bielu)! - Add `ScalarBrokerBridgeOptions.AllowChannels(...)` to limit the channels the Scalar broker console's proxy may publish to
  and tail. Requests for any other channel are refused with `403`. Authorization decides who may use the proxy; without an
  allow-list, an authorized caller can reach any topic the connection's credentials allow, not only the documented
  channels. Without `AllowChannels`, every channel is allowed, as before.

### Patch Changes

- [#200](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/200) [`86cf264`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/86cf2645017c6a91368b4f19fe36c984b506c216) Thanks [@bielu](https://github.com/bielu)! - Security: `Bielu.AspNetCore.AsyncApi.Scalar.SignalR.Aspire` and `Bielu.AspNetCore.AsyncApi.Scalar.Grpc.Aspire` now depend
  on Scalar.Aspire 0.15.0, which brings Aspire.Hosting 13.6.5. Through Scalar.Aspire 0.11.12 they pulled in
  Aspire.Hosting 13.2.1, affected by [GHSA-f7vh-h5g3-7jrh](https://github.com/advisories/GHSA-f7vh-h5g3-7jrh) (high).
  The broker console's Kafka driver moves to Confluent.Kafka 2.15.0, the version Aspire.Confluent.Kafka 13.6.5 uses.

- [#199](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/199) [`c232472`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c23247228a3efc8da2fa71587c7466b7c2a76edc) Thanks [@bielu](https://github.com/bielu)! - Update ByteBard.AsyncAPI.NET, ByteBard.AsyncAPI.NET.Bindings and ByteBard.AsyncAPI.NET.Readers from 4.0.0-beta.21 to
  the stable 4.0.0, so the packages no longer depend on a prerelease. No API changes were needed.

- [#190](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/190) [`f5dac3c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/f5dac3c96d6585380f8829fed749b87906f7fafe) Thanks [@bielu](https://github.com/bielu)! - Fix: two different channel names that produce the same channel key once characters not allowed in a component key are
  removed (for example `orders/created` and `orderscreated`) now fail generation with an error naming both channels.
  They used to be merged into one channel that kept the first channel's address and carried both channels' messages and
  operations. Message, operation and schema ids already failed the same way.

- [#191](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/191) [`771975e`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/771975e0d1b05b048961ef7615fc7f0a7b0deed8) Thanks [@bielu](https://github.com/bielu)! - Fix: a channel listing several servers in `[Channel(Servers = ...)]` now references every one of them. A server whose
  name ends another listed server's name (`prod` after `eu-prod`) was treated as already referenced and left out.

- [#194](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/194) [`300c0f1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/300c0f165c97ab937cfcaa6dc9e0ab209d61663b) Thanks [@bielu](https://github.com/bielu)! - Fix: `[AsyncApi]` types in a referenced assembly that has not been loaded yet are now found. Only the assemblies already
  loaded into the app domain were scanned, so channels kept in a contracts library could be missing from the document
  until some code happened to touch one of that library's types. The references of every loaded application assembly
  are now followed and loaded (framework assemblies are skipped).

  The scanned assemblies are now ordered by name, so channels and operations come out in the same order regardless of the
  order assemblies were loaded in. A document that declares channels in more than one assembly may list them in a
  different order than before; the content is unchanged.

- [#205](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/205) [`1a30fe9`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1a30fe969e61497000c949aaef54094d71b7b0d6) Thanks [@bielu](https://github.com/bielu)! - Internal: an XML documentation link in the core package that did not resolve now points at
  `AsyncApiOptions.AddMessageBinding`, clearing the CS1574 build warning.

- [#198](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/198) [`e027cd8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e027cd8430a095334a98f72242c8bf4d402e26eb) Thanks [@bielu](https://github.com/bielu)! - `AsyncApiOptions.DocumentRoutePattern` is now marked `[Obsolete]` and will be removed in the next major version.
  Nothing reads it and setting it has no effect: the document is served from the pattern passed to `MapAsyncApi()`.
  `MapAsyncApi()` wrote it to the unnamed options instance only, so the options of a named document always reported the
  default route. Its value is unchanged in this release.

- [#193](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/193) [`5f0803f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5f0803f877e2c5b2f0cbae5aab49ef60cfdaa72f) Thanks [@bielu](https://github.com/bielu)! - Fix: concurrent requests for a document whose servers have security requirements (`AddServerSecurity`) no longer
  fail with "Collection was modified", and no longer grow the server's security list with duplicate requirements. Each
  document now gets its own copy of the servers configured with `AddServer`, instead of sharing (and adding to) the
  options' instances. For the same reason, a document transformer's edits to a server or to `info` (including its
  license and contact) now apply to that document only, rather than carrying into every later request.

  Fix: `info.termsOfService`, `info.tags`, `info.externalDocs` and `info` extensions set through `WithInfo` now reach the
  document. Only the title, version, description, license and contact were copied before.

- [#192](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/192) [`65c2cac`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/65c2cac739b2bf1efdbc345c1d1b9a3d39cf87d2) Thanks [@bielu](https://github.com/bielu)! - Fix: recursive payload types are now described completely. Where a type recurses into itself (a tree node's
  `Children`, a category's `Parent`, a person's pet whose `Owner` is a person), the schema now holds a `$ref` to that type's
  component, and the type is added to `components/schemas`. It used to be inlined one level and then written as an empty
  schema (`"items": {}`), so anything below the first level was untyped. The type's first occurrence stays inline, so
  that property keeps its own description, default and nullability. Types whose `CreateSchemaReferenceId` returns
  `null` have no component to point to, so their recursion still ends in an empty schema, now one level earlier.

- [#197](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/197) [`884d2e0`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/884d2e0855d1bc8215966a46af20b620a9c6d86a) Thanks [@bielu](https://github.com/bielu)! - Internal: the document service no longer keeps the last operation transformer context for each operation id. Nothing
  read it, and it kept the last request's scoped service provider and document alive for the lifetime of the app.

- [#206](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/206) [`9f7ceae`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9f7ceae93982c7bb7983cd23a06395fdd158d559) Thanks [@bielu](https://github.com/bielu)! - Every package now ships `THIRD-PARTY-NOTICES.md` next to `LICENSE`. It carries the MIT notice of dotnet/aspnetcore,
  which parts of the generator and the build-time tooling derive from (`Microsoft.AspNetCore.OpenApi`,
  `GetDocumentInsider`), as that license requires.

- [#196](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/196) [`6755779`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/675577925d8ac1a1307a8049c2d71910be9cf199) Thanks [@bielu](https://github.com/bielu)! - Fix: AsyncAPI 2.6 documents served as JSON are now written the same way as 3.1 ones: indented, with non-ASCII characters
  and `+`, `<`, `>` written as they are. The 2.x JSON used to be parsed and written again, which put it on one line and
  escaped those characters (`Café` became `Caf\u00E9`). The content of the document is unchanged; the ETag changes once.

## [2.2.0] - 2026-11-11

### Minor Changes

- [#187](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/187) [`6034664`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6034664c9275764785123ea00b0dc98179446ffb) Thanks [@bielu](https://github.com/bielu)! - `dotnet asyncapi`, `dotnet arazzo` and `dotnet overlay` ship `net10.0` and `net11.0` builds. `dotnet asyncapi
getdocument` generates each document on the runtime the application targets: when that differs from the runtime
  the CLI is on, it relaunches itself with the app's `runtimeconfig.json`/`deps.json`, as `dotnet getdocument` does,
  so a net11.0 app no longer crashes a CLI on .NET 10 (`Could not load file or assembly 'System.Runtime,
Version=11.0.0.0'`). Arguments, output and exit codes are unchanged, and an app on the CLI's own runtime runs
  in-process exactly as before.

  The `Bielu.AspNetCore.AsyncApi.ApiDescription.Server` MSBuild target runs once per target framework (never in the
  outer or design-time build). In a multi-targeting project with a custom `AsyncApiDocumentsDirectory`, each framework
  now writes to its own `<TargetFramework>` subfolder (opt out with `AsyncApiDocumentsPerTargetFramework=false`). It
  also passes absolute `--assembly-path`/`--file-list` paths: the relative ones it used were resolved against the tool's
  working directory, `$(OutputPath)`, and pointed one `OutputPath` too deep.

- [#184](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/184) [`f7441f6`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/f7441f642af0d8264ec2dc3dd615cc20b9e0df47) Thanks [@bielu](https://github.com/bielu)! - Add .NET 11 support. Every runtime library package (AsyncAPI core and attributes, protocols, Scalar
  consoles, Versioning, Wolverine, Avro, Protobuf, CloudEvents, XRegistry, Merger, ApiDescriptions,
  ApiCatalog, MCP, Arazzo, Overlay and the shared helpers) now ships `lib/net10.0` and `lib/net11.0`
  from the same source and public API. The `net11.0` assets use ASP.NET Core 11.0.0 packages
  (`Microsoft.AspNetCore.OpenApi` 11.0.0, `Microsoft.OpenApi` 3.11.0); the `net10.0` assets keep the
  10.0.x line, so .NET 10 consumers need no changes.

  Fixed on .NET 11: Arazzo's startup validation again reports an `AddOpenApiSource` that names a
  document never registered with `AddOpenApi`. ASP.NET Core 11 registers `IOpenApiDocumentProvider` for
  any key, so the previous keyed-lookup check accepted every name.

- [#188](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/188) [`f15de55`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/f15de556e8138c68150c34673c83e52021979148) Thanks [@bielu](https://github.com/bielu)! - Templates: `--Framework` is now a real choice (`net10.0`, the default, or `net11.0`) that reaches every generated
  project. It used to be advertised but substituted nowhere. Console and worker projects get the
  `Microsoft.Extensions.Hosting` version that matches the framework.

  Template fixes found by the new end-to-end check, which generates and builds every template for every framework:

  - generated projects enable `ImplicitUsings` and `Nullable`. Without them, `asyncapi-webapi` did not compile
    (`DateTime` not found).
  - the templates reference `Scalar.AspNetCore` 2.16.17. 2.16.15 is older than what the Scalar console packages
    require, so `asyncapi-signalr` failed to restore with a package-downgrade error (NU1605).

  `scripts/verify-aot.sh` takes the target framework as a second argument, and CI runs the AOT comparison for
  `net10.0` and `net11.0`.

- [#186](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/186) [`583ccbb`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/583ccbb79e4428a6b31c45f0c13415c49255b376) Thanks [@bielu](https://github.com/bielu)! - Support C# 15 union types on .NET 11. A `union` (or a `[Union]`-pattern type) used as a message payload
  or a payload property is described as an `anyOf` with one entry per case, matching how
  System.Text.Json serializes it (the active case, no wrapper) and how ASP.NET Core 11's OpenAPI
  generator describes it. Schema transformers now run on each union case with that case's
  `JsonTypeInfo`, as they already did for polymorphic derived types, and example providers may
  return union values. New article: [Union types](https://apidescriptions.bielu.pl/articles/union-types.html).

### Patch Changes

- [#181](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/181) [`7d42857`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7d42857ae3f009d6ec4f14077d8a9c38b72666e2) Thanks [@bielu](https://github.com/bielu)! - Move the .NET 10 Microsoft package pins to the latest servicing release: `10.0.10` → `10.0.15`
  (ASP.NET Core OpenAPI, ApiDescription.Server, test hosts, SignalR client, System.Text.Json,
  Microsoft.Extensions.Options/DependencyInjection.Abstractions), and the `10.x` Microsoft.Extensions
  libraries to `10.11.0`. `Microsoft.OpenApi` rises from `2.10.0` to `2.13.0`, the floor
  `Microsoft.AspNetCore.OpenApi` 10.0.15 declares. The `asyncapi-console` and `asyncapi-sln`
  templates now reference `Microsoft.Extensions.Hosting` 10.0.15.

- [#189](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/189) [`5cc0ee3`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5cc0ee3f4a496061a829328f8855024ff220aac9) Thanks [@bielu](https://github.com/bielu)! - Fix: the `Bielu.AspNetCore.AsyncApi` package again ships its `buildTransitive/` Native AOT directives
  (`Bielu.AspNetCore.AsyncApi.targets`, `.rd.xml`). They dropped out when the package became multi-targeted, because a
  multi-targeted project packs in its outer build, where the `<None Update>` items that included them match nothing.
  Native AOT apps that got the core package from NuGet were missing the runtime directives as a result.

  Fix: the source-generated `GeneratedAsyncApiMetadataProvider` no longer raises CS8669 in apps with nullable
  reference types enabled. It now declares `#nullable enable` and is nullable-clean.

  `scripts/verify-packages.sh` is a new release gate. It packs the solution and checks every package (`lib/` and a
  dependency group per framework, no 11.x Microsoft package in a `net10.0` group, both tool frameworks, analyzer and
  `buildTransitive/` assets). Then it builds and runs a consumer on each framework, on a CI runner that has only that
  framework's SDK. The support matrix now lists .NET 11 as supported, with end of support on 14 November 2028, the
  same day as .NET 10.

## [2.1.0] - 2026-11-04

### Minor Changes

- [#179](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/179) [`280cd7e`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/280cd7e4db64c6d6da0b1382f89703378e232fb0) Thanks [@bielu](https://github.com/bielu)! - Write custom protocol bindings as `x-` extensions, so generated AsyncAPI 3 documents validate against the AsyncAPI JSON Schema. AsyncAPI 3 bindings objects only allow the specification's binding names (`amqp`, `http`, `kafka`, `ws`, ...) and `x-` extensions, so the `signalr`, `grpc`, `webrtc` and `sse` bindings are now written under `x-signalr`, `x-grpc`, `x-webrtc` and `x-sse`. The new `SignalRProtocol.BindingKey`, `GrpcProtocol.BindingKey`, `WebRtcProtocol.BindingKey` and `SseProtocol.BindingKey` constants hold the key; `ProtocolName` is unchanged and is still a server's `protocol`.

  **Changes the generated document:** a consumer that reads `bindings.signalr` (or `grpc`, `webrtc`, `sse`) needs to read `bindings["x-signalr"]` instead. The Scalar SignalR and gRPC consoles read either key, the bare name first, so they work with documents from before and after this change, and the MCP operation search reports `x-signalr` as the `signalr` protocol.

## [2.0.2] - 2026-11-04

### Patch Changes

- [#177](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/177) [`c21cf14`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c21cf1419fa6a76883da6e526c93e1a4cd4933d6) Thanks [@bielu](https://github.com/bielu)! - Render XML documentation comments as readable text. `<see cref>`, `<see langword>`, `<see href>`, `<paramref>` and `<typeparamref>` were dropped from summaries, remarks and parameter descriptions (a summary ending "arrives as <see cref="CaseUpdated"/>." became "arrives as ."); they now render as the referenced name, keyword, link or parameter. The line breaks and indentation of multi-line comments no longer leak into descriptions: lines join with single spaces, a blank line or `<para>` starts a new paragraph, `<br/>` a new line, each list `<item>` a "- " line, and `<code>` is kept verbatim.

## [2.0.1] - 2026-11-03

### Patch Changes

- [#174](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/174) [`9c5a2be`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9c5a2be4b7cca49ff74eb27fea30f512dc19cabd) Thanks [@bielu](https://github.com/bielu)! - Keep the description and default of enum and complex-typed properties. A property whose type gets a schema reference id (an enum, or a named class or record, nullable or not) had its `[Description]` or XML-doc text written to an `x-ref-description` annotation that was never read back, and its `[DefaultValue]` written to `$ref`. Property schemas are always inline, so both now go on the schema's own `description` and `default`, as they already did for primitive properties.

## [2.0.0] - 2026-10-25

### Major Changes

- [#131](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/131) [`135457f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/135457f7a6f34563e3ea96ab8681627d33a51280) Thanks [@bielu](https://github.com/bielu)! - The attribute types moved from `Bielu.AspNetCore.AsyncApi.Attributes.Attributes` to `Bielu.AspNetCore.AsyncApi.Attributes`, dropping the doubled `Attributes` segment. Replace `using Bielu.AspNetCore.AsyncApi.Attributes.Attributes;` with `using Bielu.AspNetCore.AsyncApi.Attributes;`. The types and their members are unchanged.

- [#130](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/130) [`dfc3304`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/dfc330424f77c7557a9c70357981901ed784c0e7) Thanks [@bielu](https://github.com/bielu)! - Update the ByteBard.AsyncAPI.NET dependencies (`ByteBard.AsyncAPI.NET`, `.Bindings`, `.Readers`) from 3.0.1 to 4.0.0-beta.20. ByteBard 4.0 contains breaking changes, and its object model is exposed through this package's public API, so code that uses ByteBard types directly may need updating.

- [#134](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/134) [`13b3f6c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/13b3f6c351551d4c5f5fbb7e0017575dde04f811) Thanks [@bielu](https://github.com/bielu)! - Public collections are now typed as interfaces, so their implementation can change later without another breaking release:

  - `AsyncApiOptions.OperationBindings`, `ChannelBindings`, `MessageBindings` and `ServerBindings` are `IDictionary<string, IList<…>>` (were `Dictionary<…>`).
  - `AsyncApiOptions.IncludeOnlyChannels` is `ISet<string>` (was `HashSet<string>`). It still compares case-insensitively.
  - `AsyncApiTypeMetadata.Members` and `AsyncApiMemberMetadata.Parameters`, `Messages`, `Operations` and `MessageExamples` are `IReadOnlyList<…>` (were `List<…>`). A custom `IAsyncApiMetadataProvider` can keep passing `List<…>` instances; code that added to these lists after construction must build them up front instead.

  Code that only reads these collections, or adds through the `Add…` methods, keeps compiling unless it names the concrete type, for example `Dictionary<…> bindings = options.ChannelBindings;`.

- [#133](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/133) [`03fd585`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/03fd58554f764d73d839c36872aa2f6e63213783) Thanks [@bielu](https://github.com/bielu)! - `AsyncApiGeneratorConstants.DefaultAsyncApiVersion` is renamed to `DefaultInfoVersion`. Its value (`"1.0.0"`) is the default `info.version`, the version of the described API, and the old name read as the AsyncAPI specification version, which is `AsyncApiOptions.AsyncApiVersion`. The public constants on `AsyncApiGeneratorConstants` now have XML docs.

- [#168](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/168) [`f4fc674`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/f4fc674b21fc571e4643be4775570e1a109c3595) Thanks [@bielu](https://github.com/bielu)! - `AddAsyncApi()` and `AddAsyncApiForApiVersions()` no longer call `AddEndpointsApiExplorer()`. Document generation hasn't used ApiExplorer since the transformer contexts stopped exposing it, so registering it only added services the app might not want.

  An app that relied on `AddAsyncApi()` to register the endpoint ApiExplorer for something else, such as Swashbuckle's `AddSwaggerGen()` describing minimal APIs, must now call `builder.Services.AddEndpointsApiExplorer()` itself. That includes apps that also use controllers: `AddControllers()` registers the ApiExplorer for controllers only, so without the call their minimal APIs drop out of the Swagger document. `AddOpenApi()` registers what it needs, so apps using it are unaffected. So are apps using `AddAsyncApiForApiVersions()`, since Asp.Versioning's `AddApiExplorer()`, which it requires, registers the endpoint ApiExplorer as well.

- [#136](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/136) [`a60cb61`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/a60cb61c87546d38f40734a20d15ccb7d201ed48) Thanks [@bielu](https://github.com/bielu)! - `AsyncApiOptions.ShouldInclude` is removed. It was a `Func<ApiDescription, bool>` carried over from `Microsoft.AspNetCore.OpenApi`, but document generation never called it, so setting it had no effect. Channels come from attributes and integrations, not from ApiExplorer descriptions. Use `AddIncludedChannel(...)` / `IncludeOnlyChannels` to limit a document to specific channels, or a document transformer for anything more selective.

  `Bielu.AspNetCore.AsyncApi.Versioning` set `ShouldInclude` to filter each version's document by its ApiExplorer group. Since nothing read it, versioned documents were never filtered, and that doesn't change: each still gets the version's `info` and deprecation flag.

- [#132](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/132) [`072dd74`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/072dd74ccad4df17122dd8602b7ca4933d26b336) Thanks [@bielu](https://github.com/bielu)! - Operation attributes are now named from the application's point of view, as in AsyncAPI 3: `[SendOperation]` (`action: send`) and `[ReceiveOperation]` (`action: receive`). `OperationType` is now `Send`/`Receive` instead of `Publish`/`Subscribe`.

  `[PublishOperation]` and `[SubscribeOperation]` still work, produce the same operations as before, and are marked `[Obsolete]`. They used the AsyncAPI 2.x names, which describe the operation from the client's side, so the mapping is inverted: replace `[PublishOperation]` with **`[ReceiveOperation]`** and `[SubscribeOperation]` with **`[SendOperation]`**. A plain find-and-replace of Publish→Send would reverse your operations.

  Operations without an explicit `OperationId` get a default ID ending in the operation type, so those IDs change from `{Type}_{Method}_Publish`/`_Subscribe` to `{Type}_{Method}_Receive`/`_Send`. Set `OperationId` explicitly if something (an Arazzo workflow, a client generator) depends on the old ID.

  The source generator now also emits custom attributes derived from `[SendOperation]` or `[ReceiveOperation]`, which it used to drop silently, so the generated document matches the reflection-based one. Such an attribute must be `internal` or `public`; otherwise the new **BASYNC011** warning reports that its operation is left out of the generated document.

- [#135](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/135) [`c9a6589`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c9a6589e7a617844a96133fd3dd28cc96805585a) Thanks [@bielu](https://github.com/bielu)! - The transformer contexts no longer expose MVC ApiExplorer types. These members came from `Microsoft.AspNetCore.OpenApi`, which builds operations from HTTP endpoints. AsyncAPI documents here are built from attributes and integrations, so the members were empty or never set:

  - `AsyncApiOperationTransformerContext.Description` (`ApiDescription?`) is removed. It was always `null`.
  - `AsyncApiJsonSchemaTransformerContext.ParameterDescription` (`ApiParameterDescription?`) is removed. It was always `null` unless a transformer passed one to `GetOrCreateSchemaAsync` itself.
  - The `parameterDescription` parameter is removed from `GetOrCreateSchemaAsync` on all three contexts. It is now `GetOrCreateSchemaAsync(Type type, CancellationToken cancellationToken = default)`, so a call passing `cancellationToken:` by name keeps compiling.
  - `AsyncApiDocumentTransformerContext.DescriptionGroups` is removed. It listed the app's HTTP ApiExplorer groups. Resolve `IApiDescriptionGroupCollectionProvider` from `context.ApplicationServices` if a document transformer needs them.

### Minor Changes

- [#156](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/156) [`cb627ee`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/cb627ee76724afc92ad191147609731d9b9b7163) Thanks [@bielu](https://github.com/bielu)! - Add `WithApiCatalogItem()` to `Bielu.AspNetCore.ApiCatalog`: an endpoint convention that lists an API served from an endpoint rather than a document, such as an MCP server, as an `item` link in `/.well-known/api-catalog`. `app.MapMcp("/mcp").WithApiCatalogItem("MCP server")` lists the MCP endpoint once, however many methods it maps; routes with parameters are left out. The SignalR chat example now serves its MCP server and the API catalog together.

- [#144](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/144) [`5237114`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5237114c03df1c2fe10c637a4eaa106929d54fda) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.ApiCatalog`, a new package that serves an RFC 9727 API catalog. `MapApiCatalog()` answers `GET` and `HEAD /.well-known/api-catalog` with an RFC 9264 Linkset (`application/linkset+json` with the RFC 9727 profile) that lists every document the app serves as a `service-desc` link: those of `MapAsyncApi()`, `MapArazzo()` and `MapOpenApi()`, with their media types. `AddApiCatalog()` adds `service-doc` links (`AddServiceDoc`), other APIs or nested catalogs (`AddItem`), and the route of a non-default `MapOpenApi()` (`OpenApiRoutePattern`).

  `Bielu.AspNetCore.ApiDescriptions` gains `ApiDescriptionDocumentMetadata`, which `MapAsyncApi()` and `MapArazzo()` now add to their endpoints so the catalog can find them. An endpoint of your own can carry it too.

- [#149](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/149) [`2c0cee5`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/2c0cee5f904c96b9ed0c7723db78c67031ead399) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.AsyncApi.Avro`, a new package that describes message payloads as Apache Avro schemas. `AsyncApiOptions.AddAvroPayloads()` replaces each message's JSON Schema payload with the equivalent Avro schema, declared as `schemaFormat: application/vnd.apache.avro;version=1.9.0`. Objects become records, nullable and optional properties become unions with `null`, and arrays, maps, string enums, `int32`/`int64` and `float`/`double` are kept. The `uuid`, `date-time`, `date` and `time` formats become logical types, and recursive types are referenced by name. `WithNamespace` sets the namespace of named types, and `ForMessages` limits which messages are converted. The JSON Schemas stay under `components/schemas`, and headers are unchanged.

- [#146](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/146) [`598f71b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/598f71b261e04068a53dd70ded394994732e58d6) Thanks [@bielu](https://github.com/bielu)! - `Bielu.AspNetCore.AsyncApi.Wolverine` now describes the CloudEvents Wolverine sends. `WolverineAsyncApiOptions.DescribeCloudEvents()` turns the messages of every endpoint that sends CloudEvents into the structured-mode envelope that Wolverine's `CloudEventsMapper` writes: `type` pinned to the message type name, `source` to `WolverineOptions.ServiceName`, `datacontenttype` to `application/json; charset=utf-8`, the payload as `data`, and Wolverine's `tenantid`, `topic`, `traceid` and `traceparent` extensions. Those endpoints are the SignalR transport, broker endpoints configured with `InteropWithCloudEvents()` (detected), and any endpoint passed to `DescribeCloudEvents(...)`. Other endpoints keep the plain message; a message routed both ways gets a `{message}.cloudevent` copy for its CloudEvents channels. The package now depends on `Bielu.AspNetCore.AsyncApi.CloudEvents`, and `AddCloudEvents()` skips messages that are already structured CloudEvents.

- [#145](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/145) [`1e7af6b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1e7af6b50959ebbd292db8ab52f47c2ca7587cf2) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.AsyncApi.CloudEvents`, a new package that describes a document's messages as CloudEvents 1.0 events. `AsyncApiOptions.AddCloudEvents()` adds the required `id`, `source`, `specversion` and `type` attributes and the optional `dataschema`, `subject` and `time` to each message's headers (binary mode, the default). The header names follow the message's protocol binding, chosen from the protocol of its channels' servers: `ce-` for HTTP, `ce_` for Kafka, `cloudEvents:` for AMQP, and no prefix for MQTT 5. Existing headers are combined with `allOf`. `UseMode(CloudEventsMode.Structured)` instead wraps the payload in the `application/cloudevents+json` envelope. The event type (`WithTypePrefix`, defaulting to the message name) and source (`WithSource`) are pinned with `const` and can be overridden per message (`ConfigureMessage`). Message examples gain the attributes too.

- [#156](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/156) [`1290d2e`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1290d2edaaa00df6ca828e89e593785346d5000c) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.ApiDescriptions.Mcp`, a new experimental package (diagnostic `BIELUMCP001`) that lets AI agents build integrations from an app's own API descriptions through a Model Context Protocol server. `IMcpServerBuilder.WithApiDescriptions()` exposes every AsyncAPI, OpenAPI and Arazzo document the app serves as the resource template `apidescription://{kind}/{name}`, plus six read-only tools. `list_api_descriptions` lists the documents with their titles, specification versions and the tools that can inspect each. `find_api_operations` searches AsyncAPI operations across documents and returns a handle for each match. `get_api_operation` returns one operation's complete documented contract: channel, servers, security, messages and schemas, bindings, reply and examples, with references keyed by canonical JSON Pointer and what the document does not specify listed. These three return `structuredContent` with an `outputSchema`. `get_api_description`, `list_asyncapi_operations` and `get_asyncapi_message` return a whole document, an operation summary and one message with its references. Messages are identified by canonical pointer, so aliases and inline messages resolve. The documents are written as build-time generation writes them, overlays included. The package is built on the official `ModelContextProtocol` C# SDK 2.3, and the SignalR chat example serves it at `/mcp`.

- [#150](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/150) [`6d4c93c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6d4c93cfcb8ab2e9bebd78eabc6ef3beeadc16ea) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.AsyncApi.Protobuf`, a new package that describes payloads whose types are Protocol Buffers messages by their `.proto` source. `AsyncApiOptions.AddProtobufPayloads()` replaces the payload of every message whose type is a generated `IMessage` with `schemaFormat: application/vnd.google.protobuf;version=3` (or `2` for a proto2 file). The source is a string rendered from the message descriptor, so field numbers, scalar types, labels, proto2 defaults, maps, oneofs, nested types, enums and reserved ranges are the real wire contract. It is one self-contained file: the payload message is marked `@RootNode` and declared with every message and enum it uses, and the `google/protobuf` and `google/type` types stay imports. Other payloads keep their JSON Schema, as do messages from editions files and messages that use types from a file of another syntax, which one file can't describe faithfully. `ForMessages` limits which messages are converted.

- [#152](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/152) [`cd88871`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/cd88871efd24753b02a44c674970b0b667708cc1) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.XRegistry`, a new package that serves the messages and payload schemas of an app's AsyncAPI documents as a read-only CNCF xRegistry (1.0-rc4). `MapXRegistry()` exposes each AsyncAPI document as a message group and a schema group. Every message is a message definition that points at its payload schema with `dataschemaformat`, `dataschemauri` and `dataschemaxid`. Schemas are served as standalone JSON Schema (draft-07), Avro or Protobuf documents with `xRegistry-` headers, and `$details` returns their metadata. The registry answers the standard read API: the registry, `/capabilities`, `/model`, groups, resources, `meta` and Versions, with the `?inline` flag and RFC 9457 errors. It also serves host-based discovery at `/.well-known/xregistry`. `AddXRegistry()` sets the registry id and name and limits which documents are included.

### Patch Changes

- [#167](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/167) [`718d0dc`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/718d0dc3abe202f1410d046bf9ad9ea89593725d) Thanks [@bielu](https://github.com/bielu)! - Update `ByteBard.AsyncAPI.NET` and `ByteBard.AsyncAPI.NET.Readers` to 4.0.0-beta.21, which includes ByteBardOrg/AsyncAPI.NET#56, #58, #59 and #60. AsyncAPI 2.x documents with message traits serialize again instead of returning 500. `ByteBard.AsyncAPI.NET.Bindings` stays at 4.0.0-beta.20, the latest version published.

- [#171](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/171) [`b9ebc32`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b9ebc3236b7043d8d19977bd1cf039f2aea0b259) Thanks [@bielu](https://github.com/bielu)! - Update `ByteBard.AsyncAPI.NET.Bindings` to 4.0.0-beta.21, so all three ByteBard packages are on the same version.

- [#137](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/137) [`13ad45f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/13ad45f4f713956557b94c030e283b1be4188904) Thanks [@bielu](https://github.com/bielu)! - Drop the two AsyncAPI 2.x writer workarounds, now fixed in ByteBard (ByteBardOrg/AsyncAPI.NET#57, #58). Channel servers are referenced as `#/servers/{name}` for both versions and the 2.x writer outputs the server name. A message trait without headers is no longer given an empty `headers` schema in 2.x documents. Requires the ByteBard release that contains those fixes and ByteBardOrg/AsyncAPI.NET#56 (the JsonPointer.Net 7 conflict).

- [#137](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/137) [`5f47549`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5f47549546f172f30bf7925fec596530eb08520b) Thanks [@bielu](https://github.com/bielu)! - The broker-bindings docs no longer list the three ByteBard 3.0.1 binding bugs (WebSockets key, Kafka `schemaIdLocation` casing, SQS `fifoQueue`) as known issues, since ByteBard 4.0 fixes them. Tests now validate all three against the official AsyncAPI schema.

- [#121](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/121) [`b5e3085`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b5e3085235cae9992314a8e31c32ac2c6b9265b2) Thanks [@bielu](https://github.com/bielu)! - Internal cleanup: remove an unreachable private helper from `AsyncApiEndpointConventionBuilderExtensions`. No public API or behavior change. The repository's test-coverage measurement now covers only library code.

- [#148](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/148) [`bc25730`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bc25730b719ead82764f10422b80df58b0504aad) Thanks [@bielu](https://github.com/bielu)! - Packages now carry their family's icon on nuget.org instead of all sharing the AsyncAPI logo: protocol bindings, Scalar consoles, Arazzo, Overlay, and CLI & build tooling each have their own, drawn in the same style. The AsyncAPI core packages keep the existing logo.

- [#122](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/122) [`4837cb2`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4837cb20d61c009e62dfd0caacc6c0cbc3f8dff8) Thanks [@bielu](https://github.com/bielu)! - Fix document generation failing for any message payload with a JSON Patch property (`JsonPatchDocument` or `JsonPatchDocument<T>`). The RFC 6902 operation schemas now close their objects with the equivalent `"additionalProperties": { "not": {} }` instead of the boolean `false`, which could not be read back into the schema model. Unused internal code left over from the `Microsoft.AspNetCore.OpenApi` port is also removed.

- [#153](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/153) [`e6a25a6`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e6a25a664abf14a6970af6babc4ecee892041469) Thanks [@bielu](https://github.com/bielu)! - `Bielu.AspNetCore.AsyncApi.Scalar.SignalR.Aspire` and `Bielu.AspNetCore.AsyncApi.Scalar.Grpc.Aspire` now depend on MessagePack 2.5.307 directly. Before, they picked up 2.5.301 through `Scalar.Aspire` → `Aspire.Hosting` → `StreamJsonRpc`, which is affected by [GHSA-qhrr-8q5h-9q3h](https://github.com/advisories/GHSA-qhrr-8q5h-9q3h).

- [#127](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/127) [`4462c91`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4462c9181044f27fa5ee1044e80e5bb15a3fd46a) Thanks [@bielu](https://github.com/bielu)! - The NuGet packages now pass NuGet Package Explorer's health checks (Source Link, deterministic, compiler flags). Each package ships a `.snupkg` symbol package to the nuget.org symbol server, with Source Link pointing at the GitHub commit, and CI builds set `ContinuousIntegrationBuild` so the build is deterministic.

- [#155](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/155) [`82d7c65`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/82d7c65d11e64c3374ff5f309074901ea16c2d64) Thanks [@bielu](https://github.com/bielu)! - The standalone SignalR and gRPC Scalar console bundles now include `@scalar/api-reference` 1.76.0 (was 1.62.9). The newer Scalar no longer pulls in the `ai` / `@ai-sdk/*` versions affected by [GHSA-866g-f22w-33x8](https://github.com/advisories/GHSA-866g-f22w-33x8) or the zod affected by [GHSA-mrhx-c7xc-m3w5](https://github.com/advisories/GHSA-mrhx-c7xc-m3w5). The console build tooling also moves to vite 6.4.5, which fixes the vite and launch-editor advisories flagged by Dependabot.

## [1.4.0] - 2026-10-17

### Minor Changes

- [#110](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/110) [`8832287`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/8832287ff8c678d146826fa85eda3689eed9b64b) Thanks [@bielu](https://github.com/bielu)! - Generate Arazzo documents at build time. `dotnet getdocument` and `dotnet asyncapi getdocument` now also write the app's `AddArazzo` documents, with the version from `ArazzoOptions.Version` and serialized-document transformers (such as overlays) applied. An Arazzo document is listed under its own name, or under an `arazzo-` prefix when an AsyncAPI or OpenAPI document already has that name (`MyApi_arazzo-v1.json`); set `ArazzoOptions.BuildTimeDocumentName` to choose another name. `AddArazzo` works with or without `AddAsyncApi`, in any order.

- [#107](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/107) [`dd6b4cd`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/dd6b4cdb0d8fe2ab1e7654ac1563e3ee38136cf4) Thanks [@bielu](https://github.com/bielu)! - Add `Bielu.AspNetCore.ApiDescriptions`, a new package that owns build-time document generation (`dotnet getdocument`) for every document family. Packages register an `IBuildTimeDocumentSource` with `AddBuildTimeDocumentSource<TSource>()`, and one provider lists and writes their documents next to `Microsoft.AspNetCore.OpenApi`'s. OpenAPI names are settled first, then sources in ascending `Order`; a document keeps its own name unless an earlier document already uses it, in which case it gets its source's prefix. `Bielu.AspNetCore.AsyncApi` now depends on it and registers AsyncAPI as the first source, so existing AsyncAPI and OpenAPI file names are unchanged. Asking build-time generation for a document name it doesn't list now throws instead of being treated as an AsyncAPI document name.

- [#111](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/111) [`66ac36e`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/66ac36ea85e54a2af195397d5c07694a9796c14d) Thanks [@bielu](https://github.com/bielu)! - The source generator now picks up `[Message]` placed on a payload class, so class-level message metadata applies under Native AOT and the source-generated document matches the reflection-based one. `IAsyncApiMetadataProvider` gains a default interface member, `GetPayloadMessageAttributes()`, that the generated provider implements; providers that leave it at `null` keep reading the attribute by reflection.

- [#109](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/109) [`7c4ca87`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7c4ca87179209c2b4694048cd629ca59e5e3bbe7) Thanks [@bielu](https://github.com/bielu)! - `Bielu.AspNetCore.Arazzo` now ships its own Roslyn analyzers, with `BARAZZO` rule ids, which check workflow-builder code at compile time:

  - **BARAZZO001** (warning): `AddOpenApi()` is called after `AddArazzo()` in the same method, so build-time generation may miss the Arazzo documents.
  - **BARAZZO002** (error): a literal workflow id, step id or source name, or a marker type's derived id, isn't a valid Arazzo identifier. The builders throw this at startup.
  - **BARAZZO003** (error): a step sets no target, or more than one, of `Operation`/`OperationPath`/`Channel`/`Workflow`.
  - **BARAZZO004** (error): a `Channel` step's action is neither `"send"` nor `"receive"`.
  - **BARAZZO005** (warning): `WithCorrelationId` is set on a step that doesn't receive.
  - **BARAZZO006** (warning): a step names a source description the document never declares.
  - **BARAZZO007** (warning): `DependsOn` or `Workflow` names a step or workflow the document never defines. Nothing checked this before, not even at runtime.
  - **BARAZZO008** (info): `AddAsyncApiSource`/`AddOpenApiSource` points at a document the project never registers.

  Existing code that sets an invalid id, two step targets or an unknown action already fails at startup, and now fails to compile instead. The build-time generation docs also state exactly which registration orders affect which tools.

- [#62](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/62) [`b205404`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b2054049584860d1c50a97637e3dfc83dbdf02fe) Thanks [@bielu](https://github.com/bielu)! - Added `Bielu.AspNetCore.AsyncApi.Scalar.Broker` and the `@bielu/scalar-broker` npm bundle: an
  interactive message-broker console for the Scalar API Reference, mirroring the SignalR and gRPC
  consoles on the shared `Bielu.AspNetCore.AsyncApi.Scalar` / `@bielu/scalar-core` foundation. The
  console reads `kafka`, `mqtt` and `amqp` bindings out of your AsyncAPI document(s), prefills a
  publish editor from the channel's message payload schema, and tails the channel live.

  A browser cannot speak any of these protocols, so — unlike the gRPC console, which reaches the
  server directly over gRPC-Web — this console goes through a server-side bridge that
  `MapScalarBrokerAssets()` mounts alongside the bundle: `GET {path}/connections`,
  `POST {path}/publish`, and `GET {path}/tail` (Server-Sent Events). Driver packages implement
  `IBrokerBridge` and register connections through `AddScalarBrokerBridge(o => o.Add…Connection(…))`;
  bridges are built lazily, so a broker that is unreachable at startup cannot stop the app from
  starting.

  **The bridge can publish to your broker, so it is not open by default.** Nothing is exposed until
  `MapScalarBrokerAssets()` is called, and that call returns a convention builder covering all three
  proxy endpoints so one `RequireAuthorization(...)` protects them together. Without authorization
  metadata the proxy allows requests only in the Development environment (logging a warning once) and
  answers `403` anywhere else, unless the operator explicitly sets `AllowAnonymous`. The bundle itself
  stays unauthenticated: it is static JavaScript holding no configuration or secrets, and it is inert
  without the proxy behind it.

  Two consequences of that shape worth recording. Tail subscriptions are ephemeral and start at the
  newest offset, so opening a console never disturbs a real consumer group's committed position and
  never replays a backlog into the browser. And the tail stream is read with `fetch` +
  `ReadableStream` rather than `EventSource`, because `EventSource` cannot send the `Authorization`
  header the proxy sits behind — which also lets Scalar's auth panel drive the proxy, including API
  keys in a query parameter, which the gRPC console has to downgrade to a header.

  `Bielu.AspNetCore.AsyncApi.Scalar.Broker.Kafka` is the first driver, and the reference for the next
  ones. Tailing a topic uses a throwaway consumer group (`bielu-scalar-broker-{guid}`) starting at
  `AutoOffsetReset.Latest` with auto-commit off, so opening a console cannot move a real consumer
  group's committed offsets or replay a backlog into someone's browser. `Confluent.Kafka` is pinned to
  `2.14.0`, the version `Aspire.Confluent.Kafka` 13.4.6 already depends on, so the Aspire mini-shop
  resolves one copy rather than two. The connection descriptor sent to the browser carries a redacted
  endpoint only — any `user:password@` in `bootstrapServers` is stripped, and a plain `host:port` is
  left alone.

  Wired into the Aspire mini-shop's Order Service, which already publishes order events to Kafka and
  already declares `kafka` channel bindings.

  This package ships no `dist/scalar-plugin.mjs` and no standalone bundle, and there is no `.Aspire`
  companion. All three exist to load a console into the Scalar _container_ from a CDN, and a
  CDN-hosted broker plugin would have no server-side bridge to talk to — the broker console has to be
  mapped in the app that owns the broker connection.

- [#108](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/108) [`5d7c967`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5d7c9679cc932f66a337be76652d2f2c3f040fd3) Thanks [@bielu](https://github.com/bielu)! - The Wolverine integration now reads `[Message]` placed on message classes (title, summary, description, name, content type, headers type, bindings, correlation id, external docs, traits and tags). Explicit `WolverineAsyncApiOptions` calls such as `WithExternalDocs<T>` take precedence over the attribute, `IncludeCorrelationId()` does not override an attribute-declared correlation id, and the component key stays Wolverine's message type name (`Name` only changes the displayed `name`; `MessageId` is ignored). The attribute-to-message mapping is now shared with the core attribute pipeline.

### Patch Changes

- [#120](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/120) [`ce37962`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/ce37962c2a516d93ac10c5944f0b92cadc90b587) Thanks [@bielu](https://github.com/bielu)! - The broker console no longer offers a connection whose protocol doesn't match the selected channel. It used to fall back to every registered connection, so with only the Kafka driver installed, an `mqtt` or `amqp` channel was offered the Kafka connection, and publishing would write to a Kafka topic named after the MQTT topic or AMQP queue. Such a channel now shows that the server has no connection for its protocol. The README, docs and package readmes now say Kafka is the only driver that ships today.

- [#116](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/116) [`02a4697`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/02a469792f9505b8cda06c50044444d8a82e8082) Thanks [@bielu](https://github.com/bielu)! - Every package now ships its `LICENSE` file, and the files it produces carry the MIT license and the copyright notice: an `AssemblyMetadata("License", "SPDX-License-Identifier: MIT")` attribute in each assembly, a comment in each XML documentation file, a header in the packed MSBuild and `rd.xml` files, and a copyright line in each `PACKAGE.md`. License scanners such as ClearlyDefined can now find the license in the package files as well as in the nuspec.

## [1.3.0] - 2026-10-16

### Minor Changes

- [#100](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/100) [`71df387`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/71df387c4ef22080c38bc376e6a81bd6f97f952c) Thanks [@bielu](https://github.com/bielu)! - Add `ArazzoOptions.Version` to choose the Arazzo Specification version of the served document (`ArazzoVersion.V1_0` or `V1_1`). It defaults to `V1_1`, the version emitted before.

- [#106](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/106) [`5ff3d07`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5ff3d07ec30adb83def2caf99670a7fea75acf0a) Thanks [@bielu](https://github.com/bielu)! - Fix build-time generation (`dotnet getdocument`, `OpenApiGenerateDocuments=true`) in apps that call both `AddOpenApi()` and `AddAsyncApi()`. Previously only the AsyncAPI document was written, to `<Project>.json`, and no OpenAPI document was written. Both are now written. An AsyncAPI document whose name matches an OpenAPI one (both default to `v1`) is written as `<Project>_asyncapi-<name>.json`. Set the new `AsyncApiOptions.BuildTimeDocumentName` to choose a different name.

  Add the **BASYNC010** analyzer warning, reported when `AddOpenApi()` is called after `AddAsyncApi()` in the same method. Register OpenAPI first so build-time generation reliably writes both documents.

  The BASYNC analyzers now reach apps that reference only `Bielu.AspNetCore.AsyncApi`. Previously they ran only when `Bielu.AspNetCore.AsyncApi.Attributes` was referenced directly, so existing BASYNC warnings may appear for the first time after upgrading.

- [#105](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/105) [`d5b9fa1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/d5b9fa18dbc601a70da0607aa7ce3d3de156acce) Thanks [@bielu](https://github.com/bielu)! - Allow `[Message]` on a payload class. The class is the payload, so the type argument is optional (`new MessageAttribute()`), and its values become defaults wherever the class is used as a payload; a `[Message]` on a method still overrides them. `MessageAttribute.PayloadType` is now nullable. Class-level metadata is read by reflection and is not yet part of the source-generated (Native AOT) metadata.

- [#104](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/104) [`b841c13`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b841c13acc87e5b1c9509066495bc74dba1d5242) Thanks [@bielu](https://github.com/bielu)! - Document more of the AsyncAPI spec from Wolverine routing: `AddWolverine` gains `IncludeCorrelationId()`, `WithExternalDocs<T>()`, `WithMessageTraits<T>()`, `WithOperationTraits<T>()` and `RequireSecurity<T>()`.

### Patch Changes

- [#101](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/101) [`26fc9ff`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/26fc9ff2a9ce7eb2a4bc83bf6c8f84f935b6238f) Thanks [@bielu](https://github.com/bielu)! - Fix the source generator dropping `MessageAttribute.ContentType`, so source-generated (Native AOT) metadata now sets the same message content type as the reflection path.

## [1.2.0] - 2026-10-11

### Minor Changes

- [#90](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/90) [`5b092b2`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5b092b2457be39208a30267351d5ba736c77c7cf) Thanks [@bielu](https://github.com/bielu)! - Add `ExternalDocsUrl` and `ExternalDocsDescription` to `[Channel]`, `[PublishOperation]`/`[SubscribeOperation]` and `[Message]`. Setting a URL writes `externalDocs` on the generated channel, operation or message, including through the source generator.

- [#97](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/97) [`05b3a50`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/05b3a50e56951593a754c261434d46f1774ec4ce) Thanks [@bielu](https://github.com/bielu)! - Add `AsyncApiDocument.IsAsyncApiVersion(AsyncApiVersion)`, a public extension that tells whether a document declares a given AsyncAPI major version, so transformers no longer need to inspect the `asyncapi` string themselves.

- [#88](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/88) [`19d6ec3`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/19d6ec369dc7a63059ca798883c7b40c5852fd41) Thanks [@bielu](https://github.com/bielu)! - Add `MessageAttribute.CorrelationIdLocation` and `CorrelationIdDescription`. Setting a location (for example `$message.header#/correlationId`) writes a `correlationId` on the generated message, including through the source generator.

- [#86](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/86) [`a5c08bd`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/a5c08bd28370362b976d1adb87eeb91339992528) Thanks [@bielu](https://github.com/bielu)! - Add `AsyncApiOptions.AddMessageBinding` and `AsyncApiOptions.AddServerBinding`. Message bindings are registered in `components/messageBindings` and attached to messages declared with a matching `[Message(BindingsRef = "...")]`, which was previously ignored. Server bindings are registered in `components/serverBindings` and attached to the server of the same name.

- [#93](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/93) [`8e320d4`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/8e320d466b48174d3e655f519639a3fb720f64eb) Thanks [@bielu](https://github.com/bielu)! - Add explicit request/reply declaration to operation attributes: `ReplyChannel`, `ReplyAddressLocation`, `ReplyAddressDescription` and `ReplyMessageIds` on `[PublishOperation]`/`[SubscribeOperation]` write the operation's `reply` object (AsyncAPI 3.x).

- [#91](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/91) [`aef1d49`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/aef1d498b248b6193e39211ada543827449501aa) Thanks [@bielu](https://github.com/bielu)! - Add attribute-declared security requirements. `SecuritySchemes` on `[PublishOperation]`/`[SubscribeOperation]` and the new `AsyncApiOptions.AddServerSecurity(...)` reference schemes registered with the new `AsyncApiOptions.AddSecurityScheme(...)`, writing `security` on the generated operation or server.

- [#92](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/92) [`193f99c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/193f99c382d76dcdda6c80f222f09fe2a0bcac64) Thanks [@bielu](https://github.com/bielu)! - Add operation and message traits. Register them with `AsyncApiOptions.AddOperationTrait(...)`/`AddMessageTrait(...)` and apply them with `Traits` on `[PublishOperation]`/`[SubscribeOperation]` and `[Message]`, which writes `traits` references on the generated operation or message.

- [#97](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/97) [`50a65d2`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/50a65d275a5303c36354469d83b59141f9f6c45c) Thanks [@bielu](https://github.com/bielu)! - Document Wolverine handler responses as operation replies. A `receive` operation whose handler returns a message that has no route now gets a `reply`, addressed by the `reply-uri` header, on an address-less reply channel (AsyncAPI 3.x). `IncludeReplies()` extends this to returned messages that also have a route.

### Patch Changes

- [#87](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/87) [`e36cf8a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e36cf8a7201d3299554d72721011813ca569b747) Thanks [@bielu](https://github.com/bielu)! - Fix `AsyncApiOptions.AddChannelBinding` not attaching to the channel of the same name. The binding was registered in `components/channelBindings` but only reached a channel that named it through `[Channel(BindingsRef = "...")]`. A channel without a `BindingsRef` now gets the bindings registered under its own name; an explicit `BindingsRef` still takes precedence.

- [#83](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/83) [`60123ed`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/60123ed6ed8b5b297d2f1c824769a6a048351af3) Thanks [@bielu](https://github.com/bielu)! - Fix `MessageAttribute.Tags` being silently ignored. Tags passed to `[Message(typeof(T), "tag", ...)]` are now written to the generated message's `tags` and registered in `components/tags`, the same way operation tags already are.

## [1.1.0] - 2026-10-06

### Minor Changes

- [#77](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/77) [`88cada7`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/88cada7269e25842b97c8811e95986200a16809a) Thanks [@kboga](https://github.com/kboga)! - `[Message]` now honors `HeadersType`: the headers type gets a schema under `components/schemas` and is referenced from the message's `headers`. Added `MessageAttribute.ContentType` to set a message's `contentType` (falls back to the document's `defaultContentType` when unset).

- [#81](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/81) [`4429b97`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4429b97ed4b09712e7f467fa566eb6459e31fe0d) Thanks [@kboga](https://github.com/kboga)! - Message example providers can also implement the new `IAsyncApiMessageHeaderExampleProvider` to supply a headers example (an object mapping header names to values) alongside the payload example.

- [#80](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/80) [`7f4a42c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7f4a42c4b05aa5d61723a15dce5b90c317215574) Thanks [@kboga](https://github.com/kboga)! - Added `AsyncApiOptions.AsyncApiJsonSchemaJsonOptions` (previously documented but missing): a per-document `JsonSerializerOptions` used only for schema generation, e.g. to document payload properties in PascalCase without changing the app's runtime JSON options.

- [#82](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/82) [`1300af4`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1300af406e3be3942d8207095e9ce6df247b9188) Thanks [@bielu](https://github.com/bielu)! - New `Bielu.AspNetCore.AsyncApi.Wolverine` package. `options.AddWolverine(...)` builds channels, operations and messages from Wolverine's message routing: each route to an external transport (Kafka, SignalR, ...) becomes a `send` operation, each listener with a default incoming message type a `receive` operation, and messages are named by Wolverine's message type name (`[MessageIdentity]`), so the document uses the same names as the wire. SignalR channels resolve to the path the `WolverineHub` is mapped at and carry `signalr` bindings targeting `ReceiveMessage`; Kafka channels carry a `kafka` topic binding. Payload schemas are keyed like the attribute pipeline's, honoring `AsyncApiOptions.CreateSchemaReferenceId` (and inlined when it returns `null`); two message types whose schema ids collide fail generation with a pointer to `CreateSchemaReferenceId` rather than sharing one schema. Every route gets its own channel and operation, even when several endpoints resolve to the same address.

### Patch Changes

- [#74](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/74) [`f365e26`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/f365e26f48f20a10c9e0123720288343a44e100b) Thanks [@bielu](https://github.com/bielu)! - Document the .NET support matrix and Microsoft-aligned EOL policy, including planned .NET 11 and .NET 12 support
  and removal of EOL targets in major releases. This documentation change does not add new framework targets.

- [#79](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/79) [`fd80dcd`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/fd80dcdf2c31238bf3e196e438c479033f46383c) Thanks [@kboga](https://github.com/kboga)! - Nullable payload properties keep `null` in their schema type instead of collapsing to the non-null type (e.g. `string?` is documented as `["null", "string"]`), including nullable nested object properties.

- [#70](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/70) [`9057d87`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9057d87eee68740d8db35354ee8d552ad383d5ed) Thanks [@bielu](https://github.com/bielu)! - Registered operation transformers (`AddOperationTransformer`, delegate/instance/type-based) are now actually invoked while generating operations from `[AsyncApi]` attribute metadata. Previously they were activated and disposed but never executed. `AsyncApiOperationTransformerContext.Description` is now nullable, since operations discovered from attribute metadata have no corresponding `ApiDescription`.

- [#76](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/76) [`45eb108`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/45eb10850a439afefaf164229e4575ddb8e6d3e1) Thanks [@kboga](https://github.com/kboga)! - `float`, `double` and `decimal` payload properties are now always documented as `type: number` with their format, even when System.Text.Json reports a string wire type (e.g. `[JsonNumberHandling(JsonNumberHandling.WriteAsString)]`). The leftover numeric-string `pattern` is dropped along with the `string` type. Nullable variants keep `null`.

- [#72](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/72) [`e934e07`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e934e07343b5f6983b7f577d149a2bf4d7badf4c) Thanks [@bielu](https://github.com/bielu)! - Fix `AsyncApiDocumentService` silently dropping payload data whenever two different types (or two different operations/messages) produced the same sanitized component key. Schema and message component keys were derived independently from the bare CLR type name (`payloadType.Name`), completely ignoring a configured `AsyncApiOptions.CreateSchemaReferenceId`, and whenever the computed key already existed in `components.schemas`/`components.messages` the existing entry was silently kept — so two payload classes with the same short name in different namespaces (e.g. `Order.V1.Created` and `Order.V2.Created`), two different closed generic types over the same open generic definition (e.g. `Envelope<Foo>` and `Envelope<Bar>`, whose CLR `Type.Name` is identical regardless of the type argument), or two different operations/messages that happened to sanitize to the same id, would generate successfully but with one of the two payloads' schema/properties missing from the document entirely, with no warning.

  Schema and message component keys are now derived through the same authoritative path the schema generator already uses to resolve `CreateSchemaReferenceId` for a type, so a custom reference id is honored consistently everywhere a component key is built, and returning `null` from it reliably inlines the schema (per its documented contract) instead of still being added to `components/schemas` under a default key. When two genuinely different payload types, messages, or operations would still collide on the same key after sanitization, generation now throws a clear `InvalidOperationException` naming both conflicting types/members instead of silently discarding one of them — the same payload `Type` reused across multiple channels continues to be deduplicated into a single shared component, which is unaffected by this change.

- [#71](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/71) [`68106c5`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/68106c5ce932b60e8627a4eadd535dc96d5764f7) Thanks [@bielu](https://github.com/bielu)! - Fix `AsyncApiDocumentService` leaking disposable schema/operation transformer instances whenever document generation failed. Activation (`InitializeTransformers`, which turns a type-based `AddSchemaTransformer<T>`/`AddOperationTransformer<T>` registration into a per-request instance) and attribute-based population both ran outside the `try/finally` that disposed transformers, so an exception thrown while activating a transformer or while generating schemas/messages/operations (including a schema transformer itself throwing, or a cancelled `CancellationToken`) skipped disposal entirely for every instance already created — a straightforward resource leak for any transformer that owns unmanaged resources. The finalizer also disposed every instance in one pass without a fallback for a disposal failure part-way through, so one throwing `Dispose()`/`DisposeAsync()` stopped the remaining instances from being released, and a disposal failure occurring alongside a generation failure could hide the original error.

  Generation now owns exactly the transformer instances it activates per request: each type-based transformer is tracked the moment it is successfully constructed, so a partial activation failure (e.g. the third of four registered transformers throws in its constructor) still disposes the ones already created. Cleanup always runs — on success, on a population/generation failure, and on cancellation — and always attempts every owned instance even if disposing an earlier one throws; a disposal failure is now itself surfaced (as an `AggregateException` alongside the original error when both occurred, or directly when generation otherwise succeeded) instead of being silently swallowed or masking the real failure. A caller-supplied transformer instance (registered via `AddSchemaTransformer(IAsyncApiSchemaTransformer)`/`AddOperationTransformer(IAsyncApiOperationTransformer)`, which is reused across every generation request) is never disposed by this per-request cleanup — that instance's lifetime remains the caller's responsibility, same as before.

## [1.0.2] - 2026-08-23

### Patch Changes

- [#68](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/68) [`573cc66`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/573cc66c48b6f1215c078f6c128b05bec9c1c73d) Thanks [@bielu](https://github.com/bielu)! - Fix `AsyncApiJsonSchemaService` throwing when a documented message type has a property that produces the JSON Schema `"enum"` keyword — most commonly an enum serialized with `JsonStringEnumConverter`. `System.Text.Json.Schema.JsonSchemaExporter` emits that keyword as a plain array of values, but the generated schema's `Enum` property is typed `IList<AsyncApiAny>`, and no `JsonConverter` was registered for `AsyncApiAny` anywhere in the schema-deserialization pipeline used by `AsyncApiJsonSchemaService`, so `JsonSerializer.Deserialize` threw `JsonException` the moment that keyword appeared — for any consumer whose documented AsyncAPI message contained an enum property. Adds `AsyncApiAnyJsonConverter` and registers it on the `JsonSerializerOptions` used to build `AsyncApiJsonSchemaContext`.

## [1.0.1] - 2026-08-08

### Patch Changes

- [#65](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/65) [`e41bdcb`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e41bdcb39591813f63497f6157c1d1bedb28651e) Thanks [@AmmonRoberts](https://github.com/AmmonRoberts)! - Removed BASYNC009 analysis rule from AsyncApiAttribute.

## [1.0.0] - 2026-08-02

### Major Changes

- [#60](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/60) [`6e0fece`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6e0fecec3f52e45521931fc808723478fb23a0bc) Thanks [@bielu](https://github.com/bielu)! - First stable release.

  Everything in this changelog shipped only to the `1.0.0-beta.*` pre-release channel until now. The
  public API of `Bielu.AspNetCore.AsyncApi` is baselined at this version
  (`PublicAPI.Shipped.txt`), and the `BASYNC001`–`BASYNC009` analyzer rules move from unshipped to
  `Release 1.0.0`, so from here on an accidental break in either surface is caught at build time rather
  than discovered by a consumer.

  This entry also exists to pin the version arithmetic. The shared-version placeholder
  (`build/changeset/nuget-suite`) is held at `0.0.0` and this major bump lands it exactly on `1.0.0` —
  without it the accumulated minor changesets would have produced `1.1.0` as the first stable version,
  which the `dotnet new` templates (which pin `Version="1.0.0"`), the documentation and the existing
  `1.0.0-beta.*` channel all contradict.

### Minor Changes

- [#52](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/52) [`1dc09b6`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1dc09b65075fabf81f2f0e0b3e6a3d3caf656832) Thanks [@bielu](https://github.com/bielu)! - Added `Bielu.AspNetCore.Arazzo`, the ASP.NET Core integration for the Arazzo workflow spec library added in the previous release. Mirrors the core AsyncAPI package's shape: `AddArazzo`/`MapArazzo`, a fluent workflow/step builder (`AddWorkflow`, `Step`, `Channel`, `OperationPath`, `Operation`, `SuccessCriteria`, `Output`, ...), and — the differentiating feature — self-wiring `sourceDescriptions` against this same app's own live AsyncAPI (`AddAsyncApiSource`) and OpenAPI (`AddOpenApiSource`) documents via new `OpenApiSourceResolver`/`AsyncApiSourceResolver` implementations of PR13's `IArazzoSourceResolver`. By default, every workflow step's `operationId`/`operationPath`/`channelPath` is resolved against those live documents once at app startup (`ArazzoOptions.ValidateSourceReferencesOnStartup`), so a renamed channel or operation fails startup instead of failing in production — implemented as an `IStartupFilter` rather than an `IHostedService`, since endpoint/ApiDescription data isn't available yet when user-registered hosted services run. `ArazzoWorkspace` (`Bielu.Arazzo`) also gained `TryResolveOperationPath`/`TryResolveChannelPath` convenience methods to support this.

  Workflows and steps can also be identified by a marker type rather than a string id, so cross-references move with a rename instead of silently dangling: `AddWorkflow<T>()`, `Step<T>()`, `DependsOn<T>()` (on both workflows and steps), and `Workflow<T>()`. The mapping is `ArazzoId.FromType<T>()` — the type name camel-cased, so `MeasureAndAlert` becomes `measureAndAlert` — which keeps the emitted document idiomatic and lets the string and generic forms refer to the same workflow, so the generic form can be adopted incrementally.

- [#54](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/54) [`9037c9b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9037c9bf2594f18ae13cc3686085504d6bded118) Thanks [@bielu](https://github.com/bielu)! - Added `Bielu.Arazzo.Cli` (tool command `dotnet-arazzo`), a separate CLI tool for Arazzo workflow documents with `validate`, `lint`, and `diff` commands — kept separate from `dotnet asyncapi` so `arazzo` stays independently discoverable on NuGet. `validate` runs the reader diagnostics plus `ArazzoValidator`'s structural invariants. `lint` is new: style and graph-shape checks beyond structural validation — missing summaries/descriptions, identifiers with characters that don't travel well across tooling, circular `dependsOn` graphs (step- and workflow-level), dangling same-document `dependsOn` references, and `components` entries that are declared but never referenced. `diff` compares two documents and classifies added/removed workflows and steps, step target/action changes, and source-description changes as breaking or non-breaking, with text/JSON/markdown output and `--fail-on-breaking`.

  Also extracted `Bielu.Cli.Shared`, the console-CLI infrastructure (`ConsoleCliLogger`, `CliArgumentReader`, `CliFileResolver`, and the `validate`/`diff` report renderers) that the CLI tools would otherwise have duplicated. `Bielu.AspNetCore.AsyncApi.Cli` now builds on the same shared package; its behavior and tests are unchanged, and `Bielu.Overlay.Cli` (below) is built on it from the start.

- [#50](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/50) [`5605a01`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5605a01d15ecb568fe238453bc2034b111930115) Thanks [@bielu](https://github.com/bielu)! - Added `Bielu.Arazzo.NET` and `Bielu.Arazzo.NET.Readers`, a framework-free object model, JSON/YAML writers, validation, and readers for the [Arazzo Specification](https://spec.openapis.org/arazzo/latest.html) (OpenAPI workflows). Arazzo 1.1.0 added `AsyncAPI` as a first-class `sourceDescriptions` type, letting a workflow describe steps against event channels (`channelPath`, `action: send|receive`, `correlationId`) alongside HTTP operations — this is the first PR of a multi-PR effort to bring Arazzo workflow support to the suite; see `ARAZZO-PROPOSAL.md` for the full plan. Includes a runtime-expression parser/evaluator for the spec's `$inputs`/`$outputs`/`$steps`/`$workflows`/`$sourceDescriptions`/`$components` expressions.

- [#48](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/48) [`09530ad`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/09530ad6af4ea97b7e6650a5741097797398bd0e) Thanks [@bielu](https://github.com/bielu)! - Add `validate` and `diff` commands to the `dotnet-asyncapi` CLI tool.
  The `validate` command allows validating one or more AsyncAPI documents against the specification, with support for glob patterns and strict mode.
  The `diff` command allows comparing two AsyncAPI documents and identifying breaking and non-breaking changes between them, with report support in text, JSON, and Markdown formats.

- [#44](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/44) [`4007c0d`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4007c0df70afdee596844ef2c588cb304a64d5f2) Thanks [@bielu](https://github.com/bielu)! - deprecate `Bielu.AspNetCore.AsyncApi.UI` in favour of Scalar: `MapAsyncApiUi()` is now `[Obsolete]` and the package description marks it deprecated. Render the generated document with `Scalar.AspNetCore`'s `MapScalarApiReference(options => options.AddAsyncApiDocument(...))` instead (the `MapAsyncApi()` document endpoint is unchanged), optionally with `Bielu.AspNetCore.AsyncApi.Scalar.SignalR` / `.Scalar.Grpc` for interactive protocol consoles. All in-repo examples (StreetlightsAPI, SignalRChat, GrpcGreeter, Aspire Mini Shop) were migrated off the built-in UI to Scalar.

- [#45](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/45) [`2519a39`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/2519a391f8caa6987cee3146a39a026999848bcd) Thanks [@bielu](https://github.com/bielu)! - add an interactive gRPC console for Scalar: new `Bielu.AspNetCore.AsyncApi.Scalar.Grpc` (ASP.NET Core) and `Bielu.AspNetCore.AsyncApi.Scalar.Grpc.Aspire` (Aspire hosting) packages, powered by the new `@bielu/scalar-grpc` npm bundle on the shared `Bielu.AspNetCore.AsyncApi.Scalar` / `@bielu/scalar-core` foundation. `MapScalarGrpcAssets()` serves the console bundle plus a protobuf descriptor endpoint (`{assetsPath}/descriptors`, a serialized `FileDescriptorSet` gathered from the mapped gRPC services) and `options.WithGrpcClient(...)` injects the console into Scalar. The console parses `grpc` AsyncAPI bindings, prefills JSON requests from payload schemas and invokes unary + server-streaming methods over gRPC-Web with Scalar auth passed through as call metadata; client-/bidi-streaming methods are documentation-only. Wired into the `GrpcGreeter` example (`UseGrpcWeb(DefaultEnabled = true)`).

- [#48](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/48) [`1315fc8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1315fc8302ca16bad8c42cfe307fea2e8a6c564f) Thanks [@bielu](https://github.com/bielu)! - Add support for embedding examples in AsyncAPI messages.
  Includes the `[MessageExample]` attribute for declarative example definition on message types and the `AddMessageExample<T>()` fluent configuration on `AsyncApiOptions`.
  Examples can be provided as JSON literals, via provider types, or as object instances.
  Added the `SetSchemaExampleFromMessageExample` option to automatically promote the first message example to its associated JSON schema.

- [#49](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/49) [`7c9623b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7c9623b4daf82faf5cf3ed79fbd64198ae9b5842) Thanks [@bielu](https://github.com/bielu)! - Added support for Native AOT (Ahead-of-Time) compilation. Includes a new Roslyn-based Source Generator (`Bielu.AspNetCore.AsyncApi.SourceGenerators`) that discovers `[AsyncApi]`/`[Channel]` attributes at compile time and generates metadata to avoid reflection at runtime, plus a parameterless `AddAsyncApiGeneratedMetadata()` overload for the default `v1` document. See the new [Native AOT Support](https://apidescriptions.bielu.pl/articles/native-aot.html) guide for setup instructions, including `JsonSerializerContext` configuration.

- [#54](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/54) [`8a1ca45`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/8a1ca45a76043075de4b2b2d9137f7c4ef0cf649) Thanks [@bielu](https://github.com/bielu)! - Added `Bielu.Overlay.Cli` (tool command `dotnet-overlay`), a CLI for the OpenAPI Overlay support added alongside it. `apply` transforms a description with one or more overlays; `validate` checks overlay documents on their own terms, without a target description in hand, which is what makes it usable as a CI gate on the overlays themselves.

  Repeated `--overlay` arguments are applied **in the order given**, each against the result of the last — the same sequencing the specification requires of actions within a single overlay — so `--overlay strip-internal.yaml --overlay add-metadata.yaml` strips first and then annotates what survived. Nothing is written when application reports errors, so a partially transformed document is never left for a later build step to pick up. `--strict` promotes a `target` that matches zero nodes from a warning to an error: the specification permits zero matches, but in a pipeline that almost always means the overlay has drifted out of sync with the description, and failing the build beats silently publishing an untransformed document.

  Since the engine works on a `JsonNode` tree rather than a typed object model, `--file` accepts OpenAPI, AsyncAPI, or Arazzo descriptions in either JSON or YAML. Output format follows `--format` when given, otherwise the `--output` extension (`.yaml`/`.yml` → YAML) as `dotnet asyncapi merge` already does, and defaults to JSON when writing to standard output so the command pipes cleanly.

  Supporting that round-trip, `Bielu.Spec.Shared` gained `JsonNodeToYamlConverter`, the inverse of its existing `YamlToJsonNodeConverter` — without it a YAML description could only ever be written back out as JSON. Strings that would otherwise read back as another type are quoted, which matters for values like Arazzo's `channelPath` (`{$sourceDescriptions.events.url}#/channels/...`), where an unquoted leading `{` would parse as a YAML flow mapping.

  Fixed while building it: `YamlToJsonNodeConverter` did not treat an **empty plain scalar** as null, so a YAML field written `description:` with no value was read as an empty string rather than null. Quoted `""` was, and remains, an empty string. This also affects `Bielu.Arazzo.NET.Readers`, which shares the converter.

- [#56](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/56) [`2436333`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/243633325c37e95fcaa9fafe18e668a4e5884d62) Thanks [@bielu](https://github.com/bielu)! - Added `Bielu.AspNetCore.AsyncApi.Overlay` and `Bielu.AspNetCore.Arazzo.Overlay`, which apply OpenAPI Overlays **inside the generation pipeline** rather than as a post-processing step: `options.AddOverlay("overlays/public.yaml")` on `AsyncApiOptions` or `ArazzoOptions` means `GET /asyncapi/v1.json` and `GET /arazzo/workflows.json` are already transformed — no build step and no second artifact to keep in sync. Overlays apply in registration order, work on JSON and YAML routes alike, and also run for build-time document generation so a checked-in document and the served one never disagree about whether the overlay ran. `ConfigureOverlays(o => o.Strict = true)` turns a `target` matching zero nodes from a logged warning into a failure, which is what you want in CI. Overlay files are read once on first use, so a missing file cannot break startup, and failures throw rather than silently serving an untransformed document.

  Overlays are applied at the **serialization boundary**, not through `AddDocumentTransformer` — that hands transformers a typed `AsyncApiDocument`, so an overlay there would need a serialize→overlay→deserialize round trip and would stake correctness on the serializer round-tripping losslessly. Overlay targets are JSONPath expressions over the wire representation, which has no faithful typed equivalent.

  Both packages are thin adapters over a new general-purpose hook in the packages they extend: `IAsyncApiSerializedDocumentTransformer` (with `AsyncApiOptions.AddSerializedDocumentTransformer`) in the core AsyncAPI package, and `IArazzoSerializedDocumentTransformer` in `Bielu.AspNetCore.Arazzo`. Both are usable on their own to rewrite a serialized document without taking any overlay dependency. As part of wiring this in, `AsyncApiDocumentProvider`'s AsyncAPI v3 build-time path now buffers through `AsyncApiSerializationHelper` instead of writing straight to the `TextWriter`; output is unchanged.

  Conformance: the OpenAPI Initiative's own fixtures are now vendored from the [Overlay-Specification](https://github.com/OAI/Overlay-Specification) repository (Apache-2.0) and run against the engine — 8 `compliant-sets` apply-semantics triples, which pass unmodified including under `Strict`, plus 67 document-validity fixtures across the 1.0 and 1.1 schemas. Those surfaced three real gaps in `OverlayValidator`, now fixed: duplicate `actions` entries are rejected (`uniqueItems`), unknown non-`x-` members are rejected on the root/`info`/action objects, and a malformed `overlay` version string such as `1.1` is now an **error** rather than a warning. A well-formed but unsupported version (`1.2.0`, `2.0.0`) remains a warning and still applies the newest known semantics, so forward compatibility is unchanged.

  Two upstream `pass/` fixtures are deliberately rejected, recorded with reasons in the conformance test: the specification's own traits example targets `$.paths.*.get[?@.x-oai-traits.paged]`, which is not valid RFC 9535 — member-name shorthand admits no hyphen, so the conformant spelling is `@['x-oai-traits']`. Overlay 1.1.0 pins `target` to RFC 9535 but upstream's schema only checks that it starts with `$`, which is why the fixture is filed as passing.

- [#55](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/55) [`5572daf`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5572daf516f3e1a4535099eb7e216dc4d2ce08de) Thanks [@bielu](https://github.com/bielu)! - Added `Bielu.Overlay.NET` and `Bielu.Overlay.NET.Readers`, a framework-free object model, reader, validator, and apply engine for the [OpenAPI Overlay Specification](https://spec.openapis.org/overlay/latest.html) — the OAI's companion spec for declarative, repeatable transformations of an API description. Supports both 1.0.0 and 1.1.0 with version-gated semantics: 1.1.0 added the `copy` action, pinned `target` to RFC 9535 JSONPath, and legalized primitive targets and array concatenation, so a document declaring `1.0.0` gets 1.0.0 behaviour and using a 1.1.0-only feature there is reported rather than silently applied.

  The engine operates on `System.Text.Json.Nodes.JsonNode` and nothing else. The Overlay Specification is written against OpenAPI, but its mechanism — select nodes by JSONPath, then merge/copy/remove — carries no OpenAPI-specific assumptions, so **overlays here apply to AsyncAPI and Arazzo documents as readily as to OpenAPI ones**. That is not something an implementation bound to a particular object model can do, and it is the reason this exists in a repository that generates AsyncAPI.

  Note that targeting anything other than OpenAPI is **not sanctioned by the specification today**: the OAI closed [Overlay-Specification#268](https://github.com/OAI/Overlay-Specification/issues/268) as `not planned` in February 2026, on the grounds that it "is not a 'core function' of this specification, which is intended for OpenAPI descriptions". We have filed [#367](https://github.com/OAI/Overlay-Specification/issues/367) to revisit it, now with draft PR [#370](https://github.com/OAI/Overlay-Specification/pull/370) (`targetFormat`), arguing that released Arazzo 1.1.0 already normatively defines a source `type` of `"openapi" | "asyncapi" | "arazzo"`, so Overlay would be adopting an existing OAI value set rather than inventing a registry. That discussion is open, and an OAI maintainer has said the group remains "pretty well aligned" with the reasoning in #268, so treat AsyncAPI/Arazzo targeting as an extension this library offers rather than a conformance claim. Behaviour against OpenAPI documents is spec-exact regardless, keeping overlays portable to other tooling.

  Worth knowing when writing an Arazzo overlay: Arazzo keys `workflows`, `steps`, and `sourceDescriptions` as **arrays of objects carrying an id field**, where OpenAPI and AsyncAPI use maps. There is no `$.workflows.measureAndAlert` to target, so every Arazzo target is a filter expression (`$.workflows[?@.workflowId == 'measureAndAlert']`) and every removal deletes an array element rather than a map key. Both styles are covered by tests and shown side by side in the example. `OverlayApplier.Apply` never mutates its input, so one overlay can be applied to many documents; application is best-effort, reporting and skipping a failing action rather than aborting the rest; and an opt-in `Strict` mode turns a target matching zero nodes into an error, which is what a publishing pipeline wants.

  Also added `Bielu.Spec.Shared`, holding the YAML→`JsonNode` conversion previously private to `Bielu.Arazzo.NET.Readers`. Both spec libraries now share one copy of its plain-scalar type inference instead of duplicating it.

  Fixed in `Bielu.Arazzo.NET.Readers` at the same time: `ArazzoStringReader` decided between JSON and YAML by sniffing the first non-whitespace character, so a document written as a root-level YAML _flow mapping_ — `{ arazzo: 1.1.0, workflows: [...] }`, valid YAML that happens to begin with `{` — was handed to the JSON parser and rejected with a parse error rather than being read. JSON is now attempted first and YAML used as the fallback, so genuine JSON costs nothing while flow mappings parse correctly. `Bielu.Overlay.NET.Readers` never shipped with the bug.

  New `src/examples/OverlayDemo` applies an overlay to an AsyncAPI document end to end — removing an internal channel, filtering internal servers with an RFC 9535 filter function, merging into `info`, and replacing a primitive in place.

- [#48](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/48) [`7a28658`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7a286589f44b73611b6ac30c5673e388696f0b54) Thanks [@bielu](https://github.com/bielu)! - Added Roslyn analyzers to provide compile-time diagnostics for common AsyncAPI attribute misuses (missing [AsyncApi], operations without channels, duplicate names, unused document names, invalid payload types, invalid JSON in examples, and missing parameterless constructors for example providers). The analyzers also verify ID naming conventions and ensure basic documentation is present. The analyzers are bundled into the Bielu.AspNetCore.AsyncApi.Attributes package.

- [#57](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/57) [`8123086`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/81230861140a284ed74c8a57bb0102d7cdea67f6) Thanks [@bielu](https://github.com/bielu)! - register the Aspire consoles through Scalar's `PluginUrls` instead of replacing Scalar's bundle. `WithSignalRClient(...)` / `WithGrpcClient(...)` now call `AddPluginUrl(...)` on `ScalarAspireOptions`, so the Scalar container keeps its own bundle and only the plugin is added — the two consoles can be enabled together, and neither pins the container to the Scalar version we built against. This needs `Scalar.AspNetCore` 2.16.17 / `Scalar.Aspire` 0.11.12, the first releases carrying `PluginUrls` (both pins bumped).

  `@bielu/scalar-signalr` and `@bielu/scalar-grpc` gained a `dist/scalar-plugin.mjs` build for it: an ES module whose **default export is the plugin**, which is the contract `pluginUrls` requires (Scalar `import()`s the URL and rejects a module whose default export is not a function). It is a distinct artifact from the existing outputs, which are not interchangeable with it — `dist/plugin.js` self-installs by hooking `window.Scalar`, `dist/plugin.mjs` (gRPC) is the library entry, and `dist/standalone.js` bundles Scalar itself. The in-process ASP.NET Core packages (`MapScalarSignalRAssets()` / `MapScalarGrpcAssets()`) are unchanged and still serve `dist/plugin.js`.

  Also fixed along the way: the `configure` callback on both Aspire extensions was **dead code**. It base64-encoded the configured AsyncAPI documents into the bundle URL's query string, but nothing ever read them back — the consoles silently fell back to discovering documents from the Scalar configuration. The new module reads the payload from its own `import.meta.url`, so `options.AddDocument(...)` now actually reaches the console. The gRPC console reads the same seam to locate its protobuf descriptor endpoint, since `document.currentScript` is always `null` inside an ES module.

  Breaking, for AppHost code that named the parameter or the constant: `ScalarSignalRAspireExtensions.DefaultBundleUrl` / `ScalarGrpcAspireExtensions.DefaultBundleUrl` are now `DefaultPluginUrl` (pointing at `dist/scalar-plugin.mjs`), and the optional `bundleUrl` parameter is now `pluginUrl`. Positional callers and the common `WithSignalRClient()` / `WithGrpcClient()` forms are unaffected. Renamed rather than deprecated because no stable release has shipped yet — and because a `public const` is inlined into consuming assemblies, so changing it after 1.0.0 would be a binary break.

- [#48](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/48) [`4345dd8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4345dd8d71a35660020a0aa1a48402ddf83a82a7) Thanks [@bielu](https://github.com/bielu)! - Add an interactive SignalR console for Scalar.
  Includes `Bielu.AspNetCore.AsyncApi.Scalar.SignalR` (ASP.NET Core) and `Bielu.AspNetCore.AsyncApi.Scalar.SignalR.Aspire` (Aspire hosting) packages.
  The console allows live interaction with SignalR hubs directly from the Scalar API Reference.

- [#48](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/48) [`14e85ae`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/14e85ae5d11a522ad25c7a665316f3c318432fb9) Thanks [@bielu](https://github.com/bielu)! - Added a new `dotnet new` template pack (`Bielu.AspNetCore.AsyncApi.Templates`) providing several templates to get started with AsyncAPI:

  - `asyncapi-webapi`: Minimal API with AsyncAPI and Scalar UI.
  - `asyncapi-signalr`: SignalR Hub with AsyncAPI and interactive console.
  - `asyncapi-grpc`: gRPC Service with AsyncAPI and interactive console.
  - `asyncapi-console`: Console Application (Worker Service) with AsyncAPI attributes.
  - `asyncapi-sln`: Multi-project solution (Contracts, API, Worker).

- [#48](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/48) [`b501e52`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b501e52cf8dbc2cfbfcaa182b5858b98596fa4da) Thanks [@bielu](https://github.com/bielu)! - Add support for populating AsyncAPI descriptions from XML documentation comments.
  Includes new `IncludeXmlComments` extension methods on `AsyncApiOptions` and automatic fallback for channels, operations, messages, and schemas.

### Patch Changes

- [#60](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/60) [`17a4451`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/17a4451f3b4b277152abc5a9aade81c092089983) Thanks [@bielu](https://github.com/bielu)! - Ship the Native AOT runtime directives to consumers.

  The AOT work that made `README.md`'s "Native AOT support" claim true fixed the failure **in the
  example project**: `rd.xml` lived in `src/examples/AotStreetlights/` and was referenced by that one
  csproj. Every other application publishing Native AOT would have published, started, and then thrown
  on its first document request:

  ```text
  System.NotSupportedException: 'ByteBard.AsyncAPI.Models.ReferenceType[]' is missing native code or metadata.
  ```

  — with nothing in the documentation to explain why, because the cause lives in our dependency graph
  (`ByteBard.AsyncAPI` resolving enums from display names through `Array.CreateInstance`, which ILC
  cannot see) rather than in the consumer's code.

  The directives now ship inside the package as `buildTransitive/Bielu.AspNetCore.AsyncApi.rd.xml`,
  applied by a `.targets` alongside them whenever `PublishAot` is `true`. `buildTransitive` rather than
  `build`, because the core package is very often an indirect reference — through `.Merger`,
  `.Versioning`, a protocol extension or a Scalar console — and the directives are needed however it
  was acquired. Opt out with
  `<BieluAsyncApiIncludeRuntimeDirectives>false</BieluAsyncApiIncludeRuntimeDirectives>` to supply your
  own set.

  `scripts/verify-aot.sh` — and with it the blocking `aot-verification` CI job — now proves this from
  the consumer's side rather than ours. It packs the library into a local feed and AOT-publishes
  `src/examples/AotStreetlights` against it as an ordinary `PackageReference` consumer, outside the
  repository and inheriting none of its MSBuild conventions. The runtime directives reach that build
  only if they are packed to the right path and imported by NuGet: `RdXmlFile` resolves to
  `~/.nuget/packages/bielu.aspnetcore.asyncapi/<version>/buildTransitive/`, and the source generator
  arrives through the package's `analyzers/` folder the same way.

  The example keeps its project references by default, so `dotnet build` and the IDE work with no packing
  step; `-p:UseAsyncApiPackage=true` selects the package path. The script now compares **three**
  documents — AOT via project reference, AOT via package, and the reflection-based build — and requires
  all three to be equal once parsed as JSON. A wrong `PackagePath` fails the job instead of reaching
  consumers, which is what the previous arrangement could not catch.

  The [Native AOT](https://apidescriptions.bielu.pl/articles/native-aot.html) article documents what is
  supplied, why it is necessary, and how to override it.

- [#47](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/47) [`6ac6223`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6ac62238f45adcdb78082940884a8beb2a4dff4b) Thanks [@bielu](https://github.com/bielu)! - fix: bump `vite` from `^5.4.0` (EOL, no security backports) to `^6.4.3` in the `@bielu/scalar-signalr` and `@bielu/scalar-grpc` asset packages, clearing all open Dependabot alerts: the `server.fs.deny` bypass on Windows alternate paths (GHSA-fx2h-pf6j-xcff, high), the optimized-deps `.map` path traversal (GHSA-4w7w-66w2-5vf9), the launch-editor NTLMv2 hash disclosure via UNC paths (GHSA-v6wh-96g9-6wx3) and — via the bundled esbuild 0.25 — the esbuild dev-server open CORS issue (GHSA-67mh-4wv8-2f99). All were development-scope (vite dev server only); shipped bundles were never affected. Bundles rebuilt and verified with vite 6.

- [#60](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/60) [`c82ff6a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/c82ff6a5fe75697ce49d4c82ef3676f1eb729db6) Thanks [@bielu](https://github.com/bielu)! - Take the stable `ByteBard.AsyncAPI.NET` 3.0.1 instead of `3.0.1-beta.17`.

  This was the last thing standing between the packages and a defensible stable tag. Packing a stable
  1.0.0 while depending on a prerelease produced `NU5104` ("a stable release of a package should not
  have a prerelease dependency") — invisible for as long as our own version was `1.0.0-beta.*`, and a
  real problem once it is not: a stable release resting on a beta that can be unlisted or replaced.

  Same version number, prerelease suffix dropped, across all three packages (`ByteBard.AsyncAPI.NET`,
  `.Bindings`, `.Readers`). Verified by packing the full solution: **27 packages, zero NuGet warnings**,
  and the core package's nuspec now records `ByteBard.AsyncAPI.NET 3.0.1`. Full build and all 656 tests
  pass unchanged, which is the evidence that the stable release is the same code the betas were.

- [#60](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/60) [`5e5929f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/5e5929f3fa7e6b2d7de0bb28190900cfc7224053) Thanks [@bielu](https://github.com/bielu)! - Clear the build warnings, and pin the package sources the build restores from.

  The solution built with 154 warnings. It now builds with 20, all of which are the trim/AOT warnings
  covered by the open annotation decision (`IL2026`, `IL3050`, `IL2072` on the reflection-based
  generation path, which is still the default).

  **A new `NuGet.config` is the largest single part of that.** There was none, so the build inherited
  whatever feeds the machine happened to have configured — 72 of the warnings were `NU1507` ("there are
  N package sources defined... please map your package sources"), one per project, on any machine with
  more than one feed. That is a reproducibility problem before it is a warning: every extra feed is
  another source that can answer for any package ID in `Directory.Packages.props`. The config clears
  inherited sources, declares nuget.org, and maps it explicitly, so adding a second feed later cannot
  silently start serving an existing package ID. `packageSourceMapping` clears inherited mappings too,
  because that section merges across config files on its own — clearing the sources does not stop a
  machine-level config from narrowing what nuget.org is allowed to answer for. A forced full restore
  confirms everything this repository consumes comes from nuget.org.

  Two of the fixes are behavioural rather than cosmetic:

  - **`AsyncApiOptions.DocumentRoutePattern` was never initialised** (`CS8618`), so it was null until
    `MapAsyncApi(pattern)` assigned it — a null anything reading it earlier would see, build-time
    generation included. It now defaults to `AsyncApiGeneratorConstants.DefaultAsyncApiRoute`.
  - **The merger swallowed cancellation.** `LoadContentAsync`'s catch-all (`CS0168`, on the discarded
    exception variable) reported _any_ failure as an unavailable source, including the
    `OperationCanceledException` from cancelling the merge itself. Cancellation now propagates; a
    per-source HTTP timeout still reports the source as unavailable, which is what the catch-all is for.
  - **The merger crashed when every source was unavailable.** Skipping unreadable sources left nothing
    to merge, and the merge itself then failed on `documents[0]` with an index exception that named
    neither the sources nor the cause — the CLI printed that as its error message. `MergeAsync` now
    throws `InvalidOperationException` listing the URIs that could not be loaded. Merging remains
    best-effort whenever at least one source succeeds.

  The rest are local: nullable annotations in tests and examples, three internal `async` methods gaining
  the `Async` suffix (`VSTHRD200`), an unread primary-constructor parameter, and an `IRouteConstraint`
  cref that cannot be written unambiguously because two shared-framework assemblies declare that type.

  `AsyncApiMessageExampleTests` also moves off `WebHostBuilder`/`TestServer(IWebHostBuilder)`
  (`ASPDEPR004`/`ASPDEPR008`, deprecations scheduled to become errors) and onto the
  `Host.CreateDefaultBuilder().ConfigureWebHostDefaults(... UseTestServer())` pattern the sibling
  integration tests already use.

- [#51](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/51) [`b4bd5d1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b4bd5d135c2ce308810ce1ace1334bcef91bca32) Thanks [@bielu](https://github.com/bielu)! - Migrated the documentation site from `asyncapi.bielu.pl` to `apidescriptions.bielu.pl` (`docs/CNAME`, `PackageProjectUrl` in `src/Directory.Build.props`, README links) ahead of the stable 1.0.0 tag, since package metadata is immutable once published. Split the docfx site into separate **AsyncAPI** and **Arazzo** sections — articles and API reference are now generated independently (`docs/api/asyncapi/`, `docs/api/arazzo/`, `docs/articles/arazzo/`) with their own top-level navigation — and replaced the landing page with a two-column overview introducing both specs.

  Also completed the repo-rename follow-through: the GitHub repo has actually been renamed to `bielu/Bielu.AspNetCore.ApiDescriptions` (confirmed via `gh repo view`), so `RepositoryUrl` in `src/Directory.Build.props`, the README CI badge, `globalMetadata.repository`/`docurl` in `docs/docfx.json`, `CONTRIBUTING.md`'s upstream remote, `PACKAGE.md`, and the Scalar gRPC/SignalR console asset READMEs now all point at the new repo.

- [#48](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/48) [`a2d1d93`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/a2d1d9312d0c47ce55c6c2aeec286e0c40eccc92) Thanks [@bielu](https://github.com/bielu)! - Created a new documentation site using docfx, hosted on GitHub Pages. The documentation includes detailed guides for getting started, configuration, attributes, and protocol-specific details for SignalR, gRPC, SSE, and WebRTC.

- [#58](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/58) [`7c4adc1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7c4adc1551ca4e423588d6213d7b1d5e06b8a032) Thanks [@bielu](https://github.com/bielu)! - complete the NuGet package metadata before the first stable tag, since it cannot be changed once a version is published.

  - **License.** No package carried any license metadata — a `LICENSE` file sat at the repo root but no `PackageLicenseExpression` was ever set, so every package would have published as "License: not specified". Now `MIT` (matching `LICENSE`) via `src/Directory.Build.props`, along with a `Copyright` field. Both are inherited by all 27 packages.
  - **Descriptions.** `Bielu.AspNetCore.AsyncApi` itself had none — NuGet substitutes the package id, so the flagship package would have shipped with "Bielu.AspNetCore.AsyncApi" as its entire description. Same for `.Attributes` and `.Templates`. `.Versioning`'s one-line description was expanded to match the detail level of its siblings.
  - **Tags.** 19 of 27 packages had no `PackageTags`, including the core package — which matters because staying discoverable on the `asyncapi` search term was the stated reason for keeping `AsyncApi` in the package ids in the first place.

  Also fixes a packaging bug found while auditing: `Bielu.AspNetCore.AsyncApi.SourceGenerators` was packable, so it produced a **standalone package with no lib and no content** alongside the copy correctly bundled into `Bielu.AspNetCore.AsyncApi`'s `analyzers/dotnet/cs` folder. It is now `IsPackable=false`, matching how `Bielu.AspNetCore.AsyncApi.Analyzers` is already handled inside the Attributes package. The bundled analyzer DLLs are unaffected — both were verified present in the packed output.

- [#58](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/58) [`6d06ac5`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6d06ac5f805592edc8bc2751a763c01edec4627b) Thanks [@bielu](https://github.com/bielu)! - give every package its own nuget.org landing page. `src/Directory.Build.props` packed the **root README** into all 27 packages, so `Bielu.Overlay.NET`, `Bielu.Arazzo.NET`, `Bielu.Cli.Shared` and everything else displayed the `Bielu.AspNetCore.AsyncApi` pitch and quickstart — the wrong page for two thirds of the suite. Each package now ships a `PACKAGE.md` describing that package: what it is, how to install it, a usage example, and links to the relevant documentation article.

  A `PACKAGE.md` in the project directory is picked up automatically; projects without one still fall back to the root README, so adding a package does not break `dotnet pack` before its readme is written.

  The core package's `PACKAGE.md` already existed but was never referenced by any `PackageReadmeFile`, so it had never actually shipped. It is now wired up, and its stale reference to the removed `Bielu.AspNetCore.AsyncApi.UI` package is replaced with the current package list.

- [#40](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/40) [`7f1c1e4`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7f1c1e4ea8c6e533fad77700ad531c45aafdf6e1) Thanks [@bielu](https://github.com/bielu)! - fix: pin `@asyncapi/react-component` to exactly 3.1.3 and override `@asyncapi/specs` to the safe 6.11.1 in Bielu.AspNetCore.AsyncApi.UI, so a lockfile-less `npm install` can never float to the malicious `@asyncapi/specs@6.11.2` published in the 14 July 2026 supply-chain attack (Miasma RAT). The committed lockfile already resolved only safe versions; none of the compromised `@asyncapi/generator*` packages are in the dependency graph.

- [#60](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/60) [`2e816ab`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/2e816abbe3d63b68be22a151784d0bdb746df6d1) Thanks [@bielu](https://github.com/bielu)! - Baseline the public API surface before the stable tag, and narrow three pieces of it that were public
  by accident.

  `Microsoft.CodeAnalysis.PublicApiAnalyzers` was enabled on `Bielu.AspNetCore.AsyncApi` but not
  maintained: `PublicAPI.Shipped.txt` was empty, `PublicAPI.Unshipped.txt` had 18 entries, and the
  analyzer reported **169 further symbols** as undeclared. The whole public surface of the flagship
  package was effectively untracked, which is exactly the gate that is supposed to catch an accidental
  break after 1.0.0. All 169 are now declared, and the analyzer is enabled on
  `Bielu.AspNetCore.AsyncApi.Attributes` too (81 entries) — that is the assembly consumers' own
  contract types compile against, so a break there breaks their build rather than their document.

  Reviewing the surface rather than just recording it found three things worth changing while changing
  them is still free:

  - **`AddServer`'s overloads no longer collide.** `AddServer(name, url, protocol, string? pathName = null)`
    had the same arity as `AddServer(name, url, protocol, Action<AsyncApiServer> configure)`. RS0027
    flags that as a backcompat hazard — an optional parameter must have the most parameters among its
    overloads — and it had a sharper consequence in practice: `AddServer(name, url, protocol, null)` did
    not compile at all, because `null` converts equally well to `string?` and to
    `Action<AsyncApiServer>` (CS0121).

    The optional parameter is gone and `configure` moved to a **fifth** parameter, so each overload now
    has an arity of its own and a bare `null` unambiguously means "no path". A regression test asserts
    it, by compiling that exact call.

    **This is a source break for the four-argument delegate form**: `AddServer(name, url, protocol, server => …)`
    becomes `AddServer(name, url, protocol, pathName: null, server => …)`. Every call site in the
    repository — templates, docs, examples and tests — is updated. It also fixes a real gap: the old
    `configure` overload hardcoded `PathName` to null, so a path and a configuration callback could not
    be used together. They can now.

  - **`AsyncApiOptions.ChannelBindings` / `OperationBindings` are now get-only.** Nothing in the repo
    assigned either dictionary; callers go through `AddChannelBinding`/`AddOperationBinding`. This is a
    deliberate pre-1.0 break with a real consequence: the dictionaries' _contents_ are still fully
    mutable, but a caller can no longer **replace the dictionary instance** the way
    `options.ChannelBindings = new(...)` allowed. Build the contents up instead. Taken now because a
    setter cannot be removed once the baseline freezes.
  - **`ParameterInfoExtensions` is now internal.** A reflection helper with one call site, published as
    an extension method on `System.Reflection.ParameterInfo`, where it surfaced in IntelliSense on every
    `ParameterInfo` in any file importing the namespace.

  The entries stay in `PublicAPI.Unshipped.txt` and move to `PublicAPI.Shipped.txt` when 1.0.0 tags,
  alongside the `BASYNC001`–`BASYNC009` analyzer rules moving to their `Release 1.0.0` section. That
  move is what turns RS0017 on: from then on, removing a shipped API is a build error rather than a
  discovery made by a consumer.

  The remaining 26 packable projects are deliberately not baselined yet — the spec libraries in
  particular are young enough that freezing them now would cost more than it protects.

- [#59](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/59) [`447d1b8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/447d1b8cb91f493013ce77b384cc544e233b1dda) Thanks [@bielu](https://github.com/bielu)! - close the quality gates a stable release should hold.

  **A single-file bug.** `AsyncApiOptions.IncludeXmlComments(Assembly)` derived the XML path from `Assembly.Location`, which is an empty string for an assembly embedded in a single-file app — reducing the path to a bare `{Name}.xml` resolved against the current working directory, so XML descriptions silently went missing. It now falls back to `AppContext.BaseDirectory`.

  **The Native AOT example never actually published.** `PublishAot` flows into referenced projects as a global MSBuild property, so publishing `src/examples/AotStreetlights` failed with NETSDK1207 on the netstandard2.0 analyzer and source generator, which cannot be AOT-compiled. Both now opt out explicitly, and the new `scripts/verify-aot.sh` avoids passing `PublishAot` on the command line (a global property cannot be overridden by the projects it flows into). The example publishes through ILC now.

  **AOT verification in CI — and what it found.** Roadmap PR 9 scoped a step that publishes the AOT example and compares its document against the reflection-based build; it was never wired up. `scripts/verify-aot.sh` does exactly that, as a new `aot-verification` PR job.

  It found that **AsyncAPI generation did not work under Native AOT at all** — the document endpoint threw on every request. Three separate defects, all now fixed:

  1. `MapAsyncApi()` mapped its handler as a parameter-bound lambda, so `RequestDelegateFactory` tried to resolve `JsonTypeInfo` for the handler's own return type and threw. Now mapped as a `RequestDelegate` — which also clears the two IL warnings that were sitting on that call site.
  2. `AddAsyncApiGeneratedMetadata(...)` registered the generated provider under the **caller's** casing while `AddAsyncApi` registers keyed services **lowercased**. The `Replace` matched nothing, so the reflection provider stayed live and threw `PlatformNotSupportedException`. The source generator's entire reason for existing silently did not take effect for any document name containing an uppercase character — it worked by accident only for an all-lowercase name.
  3. `ByteBard.AsyncAPI` resolves enums from display names through `Enum.GetValues()`, which calls `Array.CreateInstance(typeof(TEnum), n)`. Constructing an array type at runtime needs metadata ILC does not emit unless told the type is used dynamically, so the endpoint threw `'ByteBard.AsyncAPI.Models.ReferenceType[]' is missing native code or metadata`. A scoped `rd.xml` roots the assembly **and each enum's array type** — the array types must be named individually, because an array is a constructed type ILC only emits when it can see it used, and `Array.CreateInstance` is invisible to that analysis. Neither `TrimmerRootAssembly` nor rooting the assembly alone is sufficient; both were tried and the failure survived unchanged.

  **Native AOT now works**, and the `aot-verification` job is **blocking**: it publishes the example both ways and asserts the served documents are identical, which is what guards against the source generator and the reflection scan silently diverging.

  `README.md`'s "✅ Native AOT support" is now a claim the build actually enforces.

  **Analyzer release tracking.** The Analyzers project had no `AnalyzerReleases.{Shipped,Unshipped}.md`, producing 9 × RS2008 and leaving the `BASYNC001`–`BASYNC009` rules undeclared — which is how consumers find out a rule was added or changed between versions. All nine are now recorded as unshipped; they move to a `Release 1.0.0` section when the stable version tags.

  **XML documentation.** Fixed every broken `<see cref>` in the core package (CS1574) plus the surrounding CS1572/CS1573. Several were wrong rather than merely unresolvable: `AsyncApiOptions.AsyncApiVersion` documented a default of `AsyncApiSpecVersion.AsyncApi3_1` — a type that does not exist, naming a value that is not the default — and `IAsyncApiOperationTransformer`'s `<param>` tags described the wrong parameters. These feed the published API reference.

  **Trim annotations.** Annotated the reflection-based helpers (`HasBindAsyncMethod`, `HasTryParseMethod`, the authorization scanner) so their trim behaviour is declared rather than inferred, and replaced a `MakeGenericType` call — which native AOT cannot do — with an equivalent structural check. That also removed a dead comparison against an open generic type, which a return type can never equal.

  Solution warnings drop from 278 to 247; all 656 tests still pass.

- [#48](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/48) [`1315fc8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/1315fc8302ca16bad8c42cfe307fea2e8a6c564f) Thanks [@bielu](https://github.com/bielu)! - Remove the obsolete `Bielu.AspNetCore.AsyncApi.UI` package.
  Users should use `Scalar.AspNetCore` or another interactive documentation tool instead.
  The `MapAsyncApiUi()` extension method and all UI-related assets have been removed from the solution.

### Additional Changes

These shipped in `1.0.0` but predate the changeset workflow, so they have no generated entry above.

- **Server-Sent Events (SSE) protocol bindings** - New `Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Sse`
  package providing a custom `sse` protocol with channel, operation, message and server bindings
  modelling the `text/event-stream` (`event`/`id`/`retry`/`data`) wire shape.
- **WebRTC protocol bindings** - New `Bielu.AspNetCore.AsyncApi.Extensions.Protocols.WebRtc` package
  providing a custom `webrtc` protocol with channel, operation, message and server bindings covering
  `RTCDataChannel` streams and SDP/ICE signaling.
- **Changeset-driven release workflow** - Contributor changes are now recorded as
  [changesets](https://github.com/changesets/changesets); the shared NuGet version and this changelog
  are updated from them via `scripts/apply-nuget-version.mjs`.
- **Fixed:** `BindingsRef` on `[Channel]` and operation attributes now actually attaches the referenced
  binding (registered via `AddChannelBinding`/`AddOperationBinding`) to the channel/operation in the
  generated document. Previously the binding was only stored under `components` and never linked.

## Pre-release channel history

Reconstructed from the packages published to the `beta` channel on NuGet.org. Dates are the first
`1.0.0-beta.*` publish for each package (all packages share the `1.0.0` base version).

### 2026-06-21 — protocol bindings

- **SignalR protocol bindings** — first `beta` publish of
  `Bielu.AspNetCore.AsyncApi.Extensions.Protocols.SignalR`, a custom `signalr` protocol with channel,
  operation, message and server bindings (plus the runnable `SignalRChat` example).
- **gRPC protocol bindings** — first `beta` publish of
  `Bielu.AspNetCore.AsyncApi.Extensions.Protocols.Grpc`, a custom `grpc` protocol with channel,
  operation, message and server bindings.

### 2026-03-12 — document merging

- **Merger** — first `beta` publish of `Bielu.AspNetCore.AsyncApi.Merger`, which merges multiple
  AsyncAPI documents into one.

### 2026-03-11 — CLI & build-time document generation

- **CLI** — first `beta` publish of `Bielu.AspNetCore.AsyncApi.Cli` (`get-document` / `merge`
  commands).
- **Build-time document generation** — first `beta` publish of
  `Bielu.AspNetCore.AsyncApi.ApiDescription.Server`, emitting the AsyncAPI document at build time.

### 2026-02-02 — initial beta

- First `beta` publish of the core packages: `Bielu.AspNetCore.AsyncApi`,
  `Bielu.AspNetCore.AsyncApi.Attributes` and `Bielu.AspNetCore.AsyncApi.UI`. This is the initial
  Saunter rewrite: fluent `AddAsyncApi()` configuration, document/schema transformers, separated
  core/attributes/UI packages, ByteBard.AsyncAPI.NET for schema handling and .NET 10 targeting
  (see [Changes from Saunter](#changes-from-saunter)).

## Changes from Saunter

This section documents the key differences between Bielu.AspNetCore.AsyncApi and the original [Saunter](https://github.com/asyncapi/saunter) library.

### New Features

- **Fluent Configuration API** - New `AddAsyncApi()` method with fluent builder pattern inspired by Microsoft.AspNetCore.OpenApi
  ```csharp
  // New fluent API
  builder.Services.AddAsyncApi(options =>
  {
      options.AddServer("mosquitto", "test.mosquitto.org", "mqtt");
      options.WithDescription("My API");
      options.WithLicense("MIT", "https://opensource.org/licenses/MIT");
  });
  ```

- **Document Transformers** - Support for `IDocumentTransformer` to customize the generated AsyncAPI document
- **Schema Transformers** - Support for `ISchemaTransformer` to customize generated schemas
- **Separate UI Package** - `Bielu.AspNetCore.AsyncApi.UI` as a standalone package with modern AsyncAPI React components
- **Separate Attributes Package** - `Bielu.AspNetCore.AsyncApi.Attributes` for annotation-only scenarios
- **.NET 10 Support** - Updated to target .NET 10

### Breaking Changes from Saunter

#### Namespace Changes

| Saunter (Old) | Bielu.AspNetCore.AsyncApi (New) |
|---------------|----------------------------------|
| `Saunter.AsyncApiSchema.v2` | `ByteBard.AsyncAPI.Models` |
| `Saunter.Attributes` | `Bielu.AspNetCore.AsyncApi.Attributes.Attributes` |
| `Saunter` | `Bielu.AspNetCore.AsyncApi.Extensions` |

#### API Changes

| Saunter (Old) | Bielu.AspNetCore.AsyncApi (New) |
|---------------|----------------------------------|
| `AddAsyncApiSchemaGeneration()` | `AddAsyncApi()` |
| `MapAsyncApiDocuments()` | `MapAsyncApi()` |
| `options.AssemblyMarkerTypes` | Auto-discovery via attributes |
| `options.AsyncApi = new AsyncApiDocument {...}` | Fluent builder: `options.AddServer()`, `options.WithDescription()` |

#### Data Structure Changes

- All data structure names now have an `AsyncApi` prefix:
  - `Info` → `AsyncApiInfo`
  - `Server` → `AsyncApiServer`
  - `License` → `AsyncApiLicense`
  - `Contact` → `AsyncApiContact`
- All data structure constructors are now parameterless

#### Dependency Changes

| Saunter | Bielu.AspNetCore.AsyncApi |
|---------|---------------------------|
| LEGO AsyncAPI.NET | ByteBard.AsyncAPI.NET |
| AsyncAPI.NET.Bindings | AsyncAPI.NET.Bindings (same) |

### Migration Example

**Before (Saunter):**
```csharp
services.AddAsyncApiSchemaGeneration(options =>
{
    options.AssemblyMarkerTypes = new[] { typeof(MyMessageBus) };
    options.AsyncApi = new AsyncApiDocument
    {
        Info = new Info("My API", "1.0.0"),
        Servers = 
        {
            ["mqtt"] = new Server("broker.example.com", "mqtt")
        }
    };
});

app.UseEndpoints(endpoints =>
{
    endpoints.MapAsyncApiDocuments();
    endpoints.MapAsyncApiUi();
});
```

**After (Bielu.AspNetCore.AsyncApi):**
```csharp
builder.Services.AddAsyncApi(options =>
{
    options.AddServer("mqtt", "broker.example.com", "mqtt");
    options.WithTitle("My API")
        .WithVersion("1.0.0");
});

app.MapAsyncApi();
app.MapAsyncApiUi();
```

### Package Comparison

| Feature | Saunter | Bielu.AspNetCore.AsyncApi |
|---------|---------|---------------------------|
| NuGet Package | `Saunter` | `Bielu.AspNetCore.AsyncApi` |
| Attributes Package | Included | `Bielu.AspNetCore.AsyncApi.Attributes` |
| UI Package | Included | `Bielu.AspNetCore.AsyncApi.UI` |
| Target Framework | .NET 6+ | .NET 10 |
| AsyncAPI Version | 2.x | 2.6.0 |
| Configuration Style | Object initialization | Fluent API |
| Document Transformers | Filters | Transformers |

## Version History

### v1.0.0 — 2026-08-02

Initial stable release of Bielu.AspNetCore.AsyncApi with the following features:

- Complete rewrite of configuration API with fluent builder pattern
- Separated packages for core, attributes, protocol bindings and the Scalar consoles
- Document and schema transformers
- Updated to ByteBard.AsyncAPI.NET for schema handling
- .NET 10 support
- Improved endpoint routing with `MapAsyncApi()`

---

## Attribution

This project is based on [Saunter](https://github.com/asyncapi/saunter) by the AsyncAPI Initiative and draws inspiration from [Microsoft.AspNetCore.OpenApi](https://github.com/dotnet/aspnetcore) for its API design.