---
"@bielu/scalar-arazzo": patch
"bielu-aspnetcore-asyncapi": patch
---

Arazzo for Scalar: a step that targets an OpenAPI 3.2 `query` operation, or an `additionalOperations` entry such as `COPY`, now resolves, by `operationId` or by `operationPath` (`#/paths/~1orders/additionalOperations/COPY`), and shows its method and path. An `operationPath` that points at a Path Item field that is no operation, such as `servers`, is no longer taken for one.

A step on one of two methods that differ only in case (`COPY` and `copy`, distinct operations in OpenAPI 3.2) links to its own sidebar entry.
