---
"@bielu/scalar-openrpc": minor
---

New npm package `@bielu/scalar-openrpc`: an OpenRPC document type for the Scalar API Reference (1.80.0 or later). A source whose `openrpc` is a version string and whose `methods` is an array is shown as its methods, each with a sidebar entry in document order, plus a Components entry when the document has components. The page shows the document's title, version, description and servers, and each method's name and summary. A method listed through `$ref` is kept, titled by its reference, never dropped. Ships the package root (`createOpenRpcPlugin`), a `<script>` bundle (`dist/plugin.js`) and a `pluginUrls` module (`dist/scalar-plugin.mjs`).
