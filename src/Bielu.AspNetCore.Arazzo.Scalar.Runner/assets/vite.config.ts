import tailwindcss from '@tailwindcss/vite'
import vue from '@vitejs/plugin-vue'
import { fileURLToPath } from 'node:url'
import { defineConfig, mergeConfig } from 'vite'
import { scalarPluginBuild } from '@bielu/scalar-core/vite'

/** Scalar's sign-in helpers, which its package doesn't export (see src/scalar-oauth.d.ts). */
const scalarOauth = fileURLToPath(new URL('./helpers', import.meta.resolve('@scalar/api-client/blocks/scalar-auth-selector-block')))

/**
 * Builds the Arazzo runner's three bundles (see @bielu/scalar-core's vite.mjs):
 * `vite build` writes the IIFE `dist/plugin.js`, `--mode module` the `pluginUrls` module
 * `dist/scalar-plugin.mjs`, and `--mode library` the package root `dist/index.mjs`.
 */
export default defineConfig(({ mode }) =>
  mergeConfig(
    scalarPluginBuild({
      root: new URL('.', import.meta.url),
      globalName: 'BieluScalarArazzoRunner',
      mode,
      // `customElement: true` compiles the SFCs' styles to strings the element registration injects.
      plugins: [vue({ customElement: true }), tailwindcss()],
    }),
    { resolve: { alias: [{ find: /^scalar-oauth\/(.*)$/, replacement: `${scalarOauth}/$1.js` }] } },
  ),
)
