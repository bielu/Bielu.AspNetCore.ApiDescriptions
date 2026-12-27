import { registerConsoleElement } from '@bielu/scalar-core'
import ArazzoAuthentication from './ArazzoAuthentication.vue'
import ArazzoRunner from './ArazzoRunner.vue'
import { AUTHENTICATION_ELEMENT_SPEC, RUNNER_ELEMENT_SPEC } from './plugin'

export { createArazzoRunnerPlugin } from './plugin'
export type { ArazzoRunnerOptions, ArazzoRunnerPlugin, ArazzoRunnerView } from './plugin'

// The package root: registers the elements the plugin's views render, and leaves adding the plugin to the caller.
// The `<script>`-tag entry (src/script.ts) also hooks `window.Scalar.createApiReference`.
registerConsoleElement(RUNNER_ELEMENT_SPEC, ArazzoRunner)
registerConsoleElement(AUTHENTICATION_ELEMENT_SPEC, ArazzoAuthentication)
