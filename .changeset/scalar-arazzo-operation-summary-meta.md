---
"@bielu/scalar-arazzo": patch
"bielu-aspnetcore-asyncapi": patch
---

Arazzo for Scalar: a step's operation shows its summary under the call signature, beside its document's title, in place of its `operationId` (`Get a bank · Bank API` rather than `GetBank · Bank API`), and no longer repeats the summary on a line of its own. The `operationId` stays as the summary's tooltip, and is still shown when the operation has no summary (#478).
