import { registerConsoleElement } from '@bielu/scalar-core'
import OpenRpcDocumentView from './components/OpenRpcDocument.vue'
import { createOpenRpcPlugin, OPENRPC_ELEMENT_SPEC } from './plugin'

/**
 * ESM entry point for Scalar's `pluginUrls` configuration (built as `dist/scalar-plugin.mjs`).
 *
 * Scalar `import()`s this module before mounting and registers the default export as a plugin, so
 * OpenRPC documents can be added to a stock Scalar bundle through JSON configuration alone. The element
 * is registered here because there is no separate bootstrap step on this path.
 */
registerConsoleElement(OPENRPC_ELEMENT_SPEC, OpenRpcDocumentView)

export default createOpenRpcPlugin()
