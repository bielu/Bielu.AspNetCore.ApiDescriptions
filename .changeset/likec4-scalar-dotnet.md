---
"bielu-aspnetcore-asyncapi": minor
---

Add `Bielu.AspNetCore.LikeC4.Scalar` and `Bielu.AspNetCore.LikeC4.Scalar.Aspire`, which draw the views of a LikeC4 model in the Scalar API Reference with the `@bielu/scalar-likec4` plugin. `MapScalarLikeC4Assets()` serves the embedded bundle, `WithLikeC4()` loads it on the page, and `AddLikeC4Document("architecture", "Architecture")` adds the model `likec4 export json` wrote, served by the app as a static file (`/{documentName}.likec4.json` by default). The `.Aspire` package's `WithLikeC4()` loads the plugin module from jsDelivr, pinned to the npm version released with it, and `AddLikeC4Document` adds model sources to a Scalar.Aspire resource.
