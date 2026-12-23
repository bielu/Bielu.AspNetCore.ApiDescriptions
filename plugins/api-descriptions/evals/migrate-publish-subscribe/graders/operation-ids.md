---
type: llm
---

The answer says that default operation ids change (the `_Publish`/`_Subscribe` suffix becomes `_Receive`/`_Send`), so anything referring to them by id, such as an Arazzo workflow, a generated client or a snapshot, must be updated, or the old id pinned with `OperationId`. It fails if it does not mention the operation id change.
