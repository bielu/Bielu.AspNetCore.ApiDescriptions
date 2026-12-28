import { installScalarPluginHook } from '@bielu/scalar-core'
import { createArazzoRunnerPlugin, optionsFromPage, RUNNER_PLUGIN_NAME } from './plugin'

// The `<script>`-tag entry, built as the IIFE `dist/plugin.js` (global `BieluScalarArazzoRunner`): the package root,
// plus a hook on `window.Scalar.createApiReference` so every Scalar API Reference on the page gets the runner.
export * from './index'

installScalarPluginHook({ pluginName: RUNNER_PLUGIN_NAME, wrappedFlag: '__bieluArazzoRunnerWrapped' }, () => createArazzoRunnerPlugin(optionsFromPage()) as never)
