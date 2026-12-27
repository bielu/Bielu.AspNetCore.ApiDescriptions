# Asking the reader

Some workflows need a decision that depends on what happened so far, such as approving a case once its details have
arrived. `Ask` has the [runner](running-workflows.md) stop after a step and ask for inputs of the workflow, and
`OnAnswer` goes to a step by the answer:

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

Without a matching `OnAnswer`, the run goes on with the next step. `OnAnswer` also takes `true` or `false`, for a boolean input, and a
marker type for the step: `OnAnswer<ApproveCase>("decision", "approve")`. A step that only passes the answer on needs
none: read it as `$inputs.decision` there.

- The names are inputs of the workflow. They are asked for once the step has succeeded instead of before the run, and
  read as `$inputs.decision` like any other, in the step's own success actions too.
- A name the workflow has no input for, or an answer its `enum` doesn't have, fails when the document is built. Inputs
  set with `WithInputsReference` aren't checked.
- `OnAnswer` refuses an input name with spaces, operators, quotes, brackets or `#` in it: a condition can't read it.

## What the reader sees

- The message is what the reader has to know to answer. It is plain text and may hold Runtime Expressions, which can
  read the step's outputs.
- An input with an `enum`, or a boolean, becomes a button per value it can have, and clicking one goes on with the run. With no
  such input, or several, there is a **Continue** button instead. Nothing is chosen beforehand.
- No `timeout` counts while the reader thinks: not the step's, nor that of a step that invoked the workflow. With the dialog closed, the workflow's button says
  **Answer needed**.
- A step that is reached again asks again, also when a `retry` action runs it first. The failed step is then only tried
  again when the same question got the same answer as last time. Otherwise the run follows the new one:
  rejecting now goes where rejecting leads. A `retry` that names a workflow always goes back to the failed step. If the
  answer has to decide, name the step that invokes that workflow instead.

## In the document

Arazzo has no step for a person, so `Ask` writes an extension on the step, and the document stays valid Arazzo. A runner
that doesn't know the extension takes these inputs before the run. In a document that isn't written with the builder,
add it yourself:

```json
"x-ask": {
  "message": "Pay {$steps.detailsAdded.outputs.amount}?",
  "inputs": ["decision", "reason"]
}
```

| Field | Required | Value |
| --- | --- | --- |
| `inputs` | yes | The names of the workflow's inputs to ask for. Without any, nothing is asked. |
| `message` | no | The text shown above them, with Runtime Expressions in braces. |

To go on by the answer, add a `goto` success action per answer to the step, with a condition such as
`$inputs.decision == 'approve'`: that is what `OnAnswer` writes. With the npm package, `askExtension` has the runner read
another name than `x-ask`.
