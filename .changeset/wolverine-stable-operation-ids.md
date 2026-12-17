---
"bielu-aspnetcore-asyncapi": patch
---

Wolverine operation ids no longer move when the document's tag filters leave an operation out. A kept operation could take the id of a removed one (`send.review.route.second`, the qualified id of another message's second route), so an Arazzo step using that id resolved to a different operation. Operations now keep the ids they have in the unfiltered document. A message's routes are also sorted by endpoint URI, since Wolverine doesn't list them in a stable order and the order decides which route gets the short id.
