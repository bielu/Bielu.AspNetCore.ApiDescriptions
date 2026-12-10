import { installScalarPluginHook } from '@bielu/scalar-core'
import { createOpenRpcPlugin, OPENRPC_ELEMENT_SPEC } from './plugin'

// The `<script>`-tag entry, built as the IIFE `dist/plugin.js` (global `BieluScalarOpenRpc`): the package
// root's exports and element registration, plus a hook on `window.Scalar.createApiReference` so every
// Scalar API Reference on the page gets the OpenRPC document type.
export * from './index'

installScalarPluginHook({ pluginName: OPENRPC_ELEMENT_SPEC.pluginName, wrappedFlag: '__bieluOpenRpcWrapped' }, () =>
  createOpenRpcPlugin(),
)
