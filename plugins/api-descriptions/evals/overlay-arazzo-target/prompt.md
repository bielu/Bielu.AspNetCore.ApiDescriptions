---
tags: [overlay]
max_turns: 8
allowed_tools: [Read, Glob, Grep, Skill]
---

My app serves an Arazzo document with `MapArazzo()`. Write an Overlay document (YAML) that removes the workflow whose `workflowId` is `internalDiagnostics` from the public copy, and show how to apply it in the app with Bielu.AspNetCore.Arazzo.Overlay so that a target that stops matching fails instead of passing silently.
