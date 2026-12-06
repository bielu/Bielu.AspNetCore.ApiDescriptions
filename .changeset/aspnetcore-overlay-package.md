---
"bielu-aspnetcore-asyncapi": minor
---

New package `Bielu.AspNetCore.Overlay` holds the spec-neutral overlay pipeline (`OverlayPipeline`, `OverlaySource`, `OverlayDocumentFormat`, `OverlayApplicationException`). These types moved out of `Bielu.AspNetCore.AsyncApi.Overlay`, so an integration can apply overlays without depending on the AsyncAPI core. Their namespace, `Bielu.AspNetCore.Overlay`, is unchanged, and `Bielu.AspNetCore.AsyncApi.Overlay` references the new package and forwards the types, so existing code and compiled assemblies keep working.
