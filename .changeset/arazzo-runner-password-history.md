---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner keeps the passwords of a run hidden in its steps when the form is edited afterwards, and hides them as well when the inputs are edited as JSON. Passwords inside objects and lists are hidden too, and so are those in the URL of a request.
