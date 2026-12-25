# @bielu/scalar-likec4

## 0.1.2

### Patch Changes

- [#468](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/468) [`ede7e51`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/ede7e51f9a46fff3b9eb9f55d74c45a06a732855) Thanks [@bielu](https://github.com/bielu)! - LikeC4 for Scalar: Markdown in view descriptions and dynamic-view step notes now renders with Scalar's own Markdown styles, so headings, lists, tables and code blocks no longer read as plain text.

## 0.1.1

### Patch Changes

- [#403](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/403) [`4c93393`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/4c933932c5bd6ede3e5e6ee579911b1993155ac2) Thanks [@bielu](https://github.com/bielu)! - The Arazzo and LikeC4 Scalar plugins now bundle DOMPurify 3.5.1, which fixes a `SAFE_FOR_TEMPLATES` bypass (GHSA-hrxw-jjj6-2g2j) and an earlier advisory (GHSA-qm7q-q8h9-jg8q). Both plugins now require `dompurify` `^3.5.0`.

## 0.1.0

### Minor Changes

- [#370](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/370) [`ee1d162`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/ee1d1625146aa7872266e1ee71ddfaa673f0d422) Thanks [@bielu](https://github.com/bielu)! - New npm package `@bielu/scalar-likec4`: a LikeC4 document type for the Scalar API Reference (1.80.0 or later). Load the JSON `likec4 export json` writes as a Scalar source and each view of the architecture model gets a sidebar entry and a section, drawn in Scalar's theme from the layout LikeC4 already computed: element shapes and colours, containers around their children, relationships solid, dashed or dotted with their labels. Dynamic views number their steps; with `variant sequence` they are drawn as sequence diagrams (lanes, lifelines, activation bars, self-steps as loops), and their steps are listed with their notes. An element or step with `navigateTo` links to the view it opens. A model that is not laid out gets a note on how to export it. Ships the package root (`createLikeC4Plugin`), a `<script>` bundle (`dist/plugin.js`) and a `pluginUrls` module (`dist/scalar-plugin.mjs`).

### Patch Changes

- [#378](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/378) [`bdbd5d8`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/bdbd5d8bd513b9fdcde2de88ed0cb54c493a2363) Thanks [@bielu](https://github.com/bielu)! - The workflow overview and LikeC4's views are drawn in one shared canvas, from the private `@bielu/scalar-graph` package. The Arazzo overview looks and behaves as before. LikeC4's views can now be panned (drag, arrow keys) and zoomed (wheel, `+`/`-`), and reset with a double-click, `0` or a **Reset view** button, which replaces the **Actual size** toggle; a view still shrinks to the page's width, never below 70 %. Each view can be downloaded as SVG or PNG.

- [#373](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/373) [`cd90e6d`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/cd90e6d46f74216bd6593d527270901a0819b4d4) Thanks [@bielu](https://github.com/bielu)! - The Arazzo and LikeC4 Scalar plugins now draw edge paths and arrowheads, fit text, pan and zoom, and export diagrams with one shared implementation, the private `@bielu/scalar-graph` package, instead of a copy each. No change to what the plugins render.

- [#379](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/379) [`214a84c`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/214a84c58de7b4efeaab78dfe7d4c6898886aee6) Thanks [@bielu](https://github.com/bielu)! - Both plugins' sequence views now lay out to one model, `SequenceLayout` from the private `@bielu/scalar-graph` package: Arazzo's layout moves out of its view into a unit-tested `layoutSequence`, and LikeC4's `sequenceDiagram` returns the same shape. Both views draw exactly what they drew before.

- [#371](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/371) [`e74dd36`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/e74dd36ef32e63291e125800ded337d8671f2103) Thanks [@bielu](https://github.com/bielu)! - The Arazzo and LikeC4 Scalar plugins now share their build setup, document-type plugin factory and Markdown rendering through the private `@bielu/scalar-core` package instead of keeping a copy each. Each package builds its three bundles from one `vite.config.ts` (`vite build --mode module` / `--mode library`). No change to what the plugins render or export.

- [#374](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/pull/374) [`6639a96`](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/commit/6639a96a2e96dcd58eef5cfb7ac21f91d69833ac) Thanks [@bielu](https://github.com/bielu)! - The Arazzo and LikeC4 Scalar plugins now take their shared document layout (page width and padding, title, kicker, muted text, Markdown, section headings) from one stylesheet in the private `@bielu/scalar-core` package, as Tailwind utilities each plugin applies in its own selectors. The compiled styles are the same.
