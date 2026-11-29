# @bielu/scalar-graph

Diagram primitives shared by the Bielu Scalar document-type plugins (`@bielu/scalar-arazzo`,
`@bielu/scalar-likec4`). Each plugin keeps its own model and layout (dagre for Arazzo, LikeC4's own export
for LikeC4); this package draws and handles what they have in common:

- **`geometry.ts`**: `splinePath` (a Graphviz Bézier route), `roundedPolylinePath` (a polyline with rounded
  corners), `arrowHead` / `edgeArrows`, `dashArray`. Points are `{ x, y }`.
- **`text.ts`**: `truncate` and `wrapText`, with widths estimated rather than measured, so a diagram draws the
  same on the page and in an exported file.
- **`pan-zoom.ts`**: pan and zoom state, zooming around a pivot, and the keyboard equivalents.
- **`export.ts`**: `standaloneSvg`, `svgToPng`, `downloadBlob`, `safeName`.
- **`use-diagram-export.ts`**: `useDiagramExport`, the SVG and PNG download actions of a diagram's export menu,
  with a status line for screen readers. The menu itself stays the plugin's (Arazzo's adds Copy as Mermaid).
- **`sequence.ts`**: `SequenceLayout`, a sequence diagram as laid out (lanes, activation bars, messages, frames),
  the model both plugins' sequence views produce and then draw their own way.
- **`GraphCanvas.vue`** (`@bielu/scalar-graph/GraphCanvas.vue`): the box a diagram is drawn in. It fits the
  drawing to the box (`shrink`, with a `minScale` floor, or `fill` for a full-window view) and lets the reader
  drag, wheel and use the keyboard to pan and zoom. Its styles are `@bielu/scalar-graph/canvas.css`, plain CSS
  with `bielu-graph-*` classes, which each plugin's `style.css` imports.

## This package is private

Like `@bielu/scalar-core`, it is **not published to npm**. The plugin packages depend on it with a `file:` link
in their `devDependencies`, and their Vite builds inline it. Unlike core it has no build step: it ships its
TypeScript and Vue source through `exports`, which `tsc` could not compile. It imports `vue`, which every plugin
already has.

Do not re-export its types from a plugin package's public API: the published `dist/types` would then reference
a module consumers cannot resolve.
