---
"@bielu/scalar-arazzo": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo view finds the channel a step targets in an AsyncAPI 2.x document. Scalar upgrades such a document to AsyncAPI 3 and renames its channels, so the view reported a declared channel as one "the loaded source doesn't declare" and didn't show or link it.
