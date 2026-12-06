# Bielu.AspNetCore.Overlay

The spec-neutral [OpenAPI Overlay](https://spec.openapis.org/overlay/latest.html) pipeline shared by the ASP.NET Core
integrations: `OverlayPipeline` applies an ordered set of overlays to a serialized JSON or YAML description at the
point it is produced, and `OverlaySource` loads an overlay from a file (lazily, once) or takes one already in memory.

Most apps don't reference this package directly. Use the integration for the description you serve, which brings it
in:

- [Bielu.AspNetCore.AsyncApi.Overlay](https://www.nuget.org/packages/Bielu.AspNetCore.AsyncApi.Overlay) for AsyncAPI
- [Bielu.AspNetCore.Arazzo.Overlay](https://www.nuget.org/packages/Bielu.AspNetCore.Arazzo.Overlay) for Arazzo

Reference it directly to apply overlays at a serialization point of your own:

```csharp
var pipeline = new OverlayPipeline();
pipeline.Add(OverlaySource.FromFile("overlays/public.yaml"));
pipeline.ApplyOptions.Strict = true;

var transformed = pipeline.Apply(json, OverlayDocumentFormat.Json, "my-document", logger);
```

The types moved here from `Bielu.AspNetCore.AsyncApi.Overlay`, keeping their `Bielu.AspNetCore.Overlay` namespace. That
package forwards them, so code compiled against it keeps working.

## Feedback & Contributing

Copyright (c) 2025 Arkadiusz Biel. Released under the [MIT license](https://licenses.nuget.org/MIT).
Bug reports and contributions are welcome at [the GitHub repository](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions).
