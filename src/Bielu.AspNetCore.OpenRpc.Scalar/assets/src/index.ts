import { registerConsoleElement } from '@bielu/scalar-core'
import OpenRpcDocumentView from './components/OpenRpcDocument.vue'
import { OPENRPC_ELEMENT_SPEC } from './plugin'

export { isOpenRpcDocument, traverseOpenRpcDocument } from './helpers/navigation'
export { createOpenRpcPlugin, openRpcDocumentType } from './plugin'
export type { ApiReferencePlugin, OpenRpcDocumentType } from './plugin'
export type {
  OpenRpcComponents,
  OpenRpcDocument,
  OpenRpcInfo,
  OpenRpcMethod,
  OpenRpcReference,
  OpenRpcServer,
  PluginNavigationEntry,
} from './types'

// The package root (`import { createOpenRpcPlugin } from '@bielu/scalar-openrpc'`, built as `dist/index.mjs`):
// register the element the document type renders, and leave adding the plugin to the caller. The
// `<script>`-tag entry (src/script.ts) also hooks `window.Scalar.createApiReference`.
registerConsoleElement(OPENRPC_ELEMENT_SPEC, OpenRpcDocumentView)
