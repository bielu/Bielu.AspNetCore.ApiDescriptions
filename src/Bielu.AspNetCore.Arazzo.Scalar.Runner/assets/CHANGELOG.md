# @bielu/scalar-arazzo-runner

## 0.1.0

### Minor Changes

- [#489](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/489) [`b8f7f17`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/b8f7f1708512d63a6b7f5967ab56a6e5b86562de) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner in Scalar can ask the reader during a run: a step with `x-ask` waits for inputs of the workflow, such as approving or rejecting what a message said, with a button per choice.

- [#484](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/484) [`94b5bba`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/94b5bba2999811daa4d29eafdcacb4adbb504d84) Thanks [@bielu](https://github.com/bielu)! - New npm package `@bielu/scalar-arazzo-runner`: runs the Arazzo workflows `@bielu/scalar-arazzo` shows in Scalar, over HTTP and message brokers, with live progress, and adds Scalar's Authentication section to sign in once for all of them.

### Patch Changes

- [#493](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/493) [`bc9071b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bc9071bb0ad7742ef3882192740a2e391486b673) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner passes on what the reader answered in a nested workflow: `$workflows.<id>.inputs` had the inputs that workflow was called with, so the calling workflow could go on as if nothing was answered.

- [#507](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/507) [`502a67a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/502a67abdaed1528ae52f90a262b9026dbc55f04) Thanks [@bielu](https://github.com/bielu)! - When a server does not answer, the Arazzo runner names the path of the operation as it is written in the document (`/reset/{code}`), rather than with the values filled in: one of them could be a password.

- [#499](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/499) [`6c0d5d8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6c0d5d817ba156630a86139a8fd011e5707f73f4) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner fills in a new UUID for each run also when the inputs are edited as JSON. Two runs sent the same one, so the second could take the first one’s messages for its own.

- [#494](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/494) [`853c837`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/853c8374eee411f62fb11e2627e7a2b11fda9853) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner only uses a broker connection named like a server of the channel that speaks the same protocol. In a document with Kafka and MQTT servers, a Kafka message could go to a connection named like the MQTT server.

- [#498](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/498) [`7a9fa3b`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/7a9fa3b8b64e4a2a67af2f5b7001a26e2bfbf70e) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner no longer runs a nested workflow whose `dependsOn` workflows did not succeed earlier in the run. The step that invokes it fails before any call, as starting such a workflow directly did.

- [#506](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/506) [`73a2f53`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/73a2f53c710784234d42ada52c8a8611442f8f0e) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner hides the passwords of a run wherever they are shown: when a request sends one under another name or inside a text, when an answer repeats it, and in error messages.

- [#495](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/495) [`dc71cb2`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/dc71cb269fa63dae0aa72a4c1364a72880a9e440) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner keeps the passwords of a run hidden in its steps when the form is edited afterwards, and hides them as well when the inputs are edited as JSON. Passwords inside objects and lists are hidden too, and so are those in the URL of a request.

- [#502](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/502) [`060755a`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/060755aabf4401330458b1b955eb8219959e280e) Thanks [@bielu](https://github.com/bielu)! - TypeScript accepts `createArazzoRunnerPlugin()` in the `plugins` of `createApiReference`, and the package’s declarations no longer import from `@bielu/scalar-arazzo`.

- [#497](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/497) [`27e2b08`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/27e2b0819a914fc97764f003cbba2c426e8b884b) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner asks again when a `retry` action first runs a step with `x-ask`, instead of using the answer given about the earlier details.

- [#505](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/505) [`9d4b711`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9d4b71112dba26b84ea68f4d07bf585962b57786) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner follows the new answer when a `retry` action first runs a step with `x-ask`: rejecting no longer repeats the call that was approved before. It does not repeat the failed step either when the step or workflow the `retry` names fails or cannot be found.

- [#509](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/509) [`990cbde`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/990cbdeec375dd7189126bb415604c905916e33a) Thanks [@bielu](https://github.com/bielu)! - When a `retry` action asks again, the Arazzo runner also compares which question was answered. A yes to rejecting an order counted as the same answer as the earlier yes to approving it, and the order was approved again.

- [#508](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/508) [`3f0e92f`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/3f0e92f083bf3107aa7ec0ca0702bdf395b9841a) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner refuses to send to a channel whose servers it cannot tell apart, also when Scalar resolved the references to them. With two servers defined the same, it used the connection of the first.

- [#496](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/496) [`ebb4e53`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/ebb4e530e9f12cb503bb4608d681c16d5631278b) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner keeps to the `timeout` of a step that sends a message while the broker bridge does not answer. The step waited for as long as another step’s request for the connections did.

- [#510](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/510) [`bee9483`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bee94831bb60c462c8d06a0831ab012260f44c26) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner also refuses a channel on servers it cannot tell apart when their properties are in another order. It used the connection of whichever server was written the same way.

- [#500](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/500) [`9dddfe1`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/9dddfe1dba72521f43dc47ab4f1ee2df4dd8d140) Thanks [@bielu](https://github.com/bielu)! - The Arazzo runner reads an input whose name ends in a dot (`$inputs.decision.`), so an `OnAnswer` on it is followed.

- [#501](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/501) [`46b5a97`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/46b5a972d9cdf61b083ebb5b137183a473f8d092) Thanks [@bielu](https://github.com/bielu)! - The Arazzo view reads the `pattern` of an input in linear time, also one with many unclosed group names.
