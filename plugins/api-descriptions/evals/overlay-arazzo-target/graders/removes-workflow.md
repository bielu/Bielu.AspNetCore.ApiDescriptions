---
type: regex
pattern: '\$\.workflows\[\?[^\n]*internalDiagnostics[^\n]*\n(?:(?![ \t]*-)[^\n]*\n){0,4}?[ \t]+remove:\s*true'
match: contains
---

The action that targets the internalDiagnostics workflow must remove it (`remove: true` within that same
list item), not update it: a target that matches but changes the workflow's summary would otherwise pass.
