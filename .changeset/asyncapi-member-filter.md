---
"bielu-aspnetcore-asyncapi": minor
---

`AsyncApiOptions.AddMemberFilter((type, member) => ...)` leaves the declared members a predicate rejects out of a document. It plugs into the same filtering API versioning uses, so it runs before any channel, message or operation is built and works with the source-generated metadata provider too. A new Filtering article lists every way to narrow a document.
