import { createDocumentTypePlugin, documentTypeOf } from '@bielu/scalar-core/document-type'
import { isOpenRpcDocument, traverseOpenRpcDocument } from './helpers/navigation'
import type { PluginNavigationEntry } from './types'

/** The custom element tag the document content is rendered as (registered by the entry points). */
export const OPENRPC_DOCUMENT_TAG = 'bielu-openrpc-document'

/** The Scalar plugin's identifier, used to detect (and de-duplicate) an existing registration. */
export const OPENRPC_PLUGIN_NAME = 'bielu-openrpc'

/** The `documentTypes[].type` claimed documents are tagged with. */
export const OPENRPC_DOCUMENT_TYPE = 'openrpc'

/** The id of the `<style>` element the document's styles are injected as. */
export const OPENRPC_STYLES_ID = 'bielu-openrpc-styles'

/** The label of the plugin's document type in Scalar's sidebar. */
export const OPENRPC_SIDEBAR_LABEL = 'OpenRPC'

/** How the element registers on the page (shared with `@bielu/scalar-core`'s element registration). */
export const OPENRPC_ELEMENT_SPEC = {
  pluginName: OPENRPC_PLUGIN_NAME,
  elementTag: OPENRPC_DOCUMENT_TAG,
  sidebarLabel: OPENRPC_SIDEBAR_LABEL,
  stylesId: OPENRPC_STYLES_ID,
} as const

/** A document type, structurally matching `PluginDocumentType` in `@scalar/types` (checked by `test/scalar-contract.ts`). */
export type OpenRpcDocumentType = {
  type: string
  detect: (document: Record<string, unknown>) => boolean
  traverse: (context: {
    documentName: string
    documentId: string
    document: Record<string, unknown>
  }) => PluginNavigationEntry[]
  content: { component: unknown }
}

/**
 * The structural shape of a Scalar API Reference plugin. Declared locally so the published
 * declaration files never reference the private core package or a specific `@scalar/types`
 * version; Scalar validates it at runtime.
 */
export type ApiReferencePlugin = () => {
  name: string
  /** Always empty: the plugin contributes a document type, not OpenAPI extensions. */
  extensions: never[]
  documentTypes: OpenRpcDocumentType[]
}

/** The OpenRPC document type: claims OpenRPC documents before the OpenAPI pipeline sees them. */
export const openRpcDocumentType: OpenRpcDocumentType = documentTypeOf({
  type: OPENRPC_DOCUMENT_TYPE,
  elementTag: OPENRPC_DOCUMENT_TAG,
  detect: isOpenRpcDocument,
  traverse: traverseOpenRpcDocument,
})

/**
 * Creates the OpenRPC plugin for the Scalar API Reference. It needs `@scalar/api-reference` 1.80.0 or later
 * (plugin `documentTypes`, scalar/scalar#10816); older versions ignore the field, and would then render an
 * OpenRPC source as an empty OpenAPI document.
 */
export const createOpenRpcPlugin = (): ApiReferencePlugin => createDocumentTypePlugin(OPENRPC_PLUGIN_NAME, openRpcDocumentType)
