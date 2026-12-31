import './index'
import { createArazzoRunnerPlugin, optionsFromModuleUrl } from './plugin'

/** ESM entry point for Scalar's `pluginUrls` configuration (built as `dist/scalar-plugin.mjs`), with the options in its own URL. */
export default createArazzoRunnerPlugin(optionsFromModuleUrl(import.meta.url))
