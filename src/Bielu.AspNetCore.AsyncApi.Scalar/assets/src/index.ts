export { getAuthState, resolveSelectedSchemes, setAuthState } from './auth'
export type { AuthSecrets, PluginAuthState, SelectedScheme } from './auth'
export { bootstrapConsole, installScalarHook, installScalarPluginHook, registerConsoleElement } from './bootstrap'
export type { ScalarPluginFactory, ScalarPluginHookSpec } from './bootstrap'
export { documentsFromScalarConfig, isDocumentRefArray, resolveDocuments } from './discovery'
export {
  deref,
  extractSecuritySchemes,
  firstServerHost,
  loadAsyncApiDocuments,
  pointer,
  protocolBinding,
  refName,
  resolveServerBaseUrl,
} from './documents'
export type { LoadedDocument } from './documents'
export { createConsolePlugin } from './plugin'
export type { ApiReferencePlugin } from './plugin'
export { createPluginModule, documentsFromModuleUrl } from './plugin-module'
export { exampleFromSchema } from './schema-example'
export { authDocumentName, consoleScope, documentSlugOf, hideConsoleByDefault, scopeConsole, showConsole } from './scope'
export type { ConsoleDocuments, ConsoleScope } from './scope'
export type {
  ConsoleBundleSpec,
  ConsoleModuleSpec,
  ConsolePluginSpec,
  DiscoveryOptions,
  DocumentRef,
  FailedDocument,
  SecuritySchemeModel,
} from './types'
