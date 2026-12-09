---
"bielu-aspnetcore-asyncapi": patch
"@bielu/scalar-arazzo": patch
"@bielu/scalar-likec4": patch
---

The Arazzo and LikeC4 Scalar plugins now bundle DOMPurify 3.5.1, which fixes a `SAFE_FOR_TEMPLATES` bypass (GHSA-hrxw-jjj6-2g2j) and an earlier advisory (GHSA-qm7q-q8h9-jg8q). Both plugins now require `dompurify` `^3.5.0`.
