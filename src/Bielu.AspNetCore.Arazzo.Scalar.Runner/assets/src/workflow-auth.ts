import { getAuthState } from '@bielu/scalar-core'
import { createAuthStore } from '@scalar/workspace-store/entities/auth'
import { createWorkspaceEventBus } from '@scalar/workspace-store/events'
import { generateClientMutators } from '@scalar/workspace-store/mutators'
import { authNameOf, type AuthState } from './credentials'

type AnyRecord = Record<string, any>
type AuthStore = ReturnType<typeof createAuthStore>

/**
 * The credentials entered on the Arazzo page, over the ones Scalar holds. Scalar's Authentication section saves to
 * the document being shown, and plugins can only read what it saved: here, where the document shown is the Arazzo
 * one, the section of a source saves to this store instead. A source nothing was entered for here has what was
 * entered in its own document.
 *
 * It lives as long as the page does, so it is the same for every workflow, and still there after a look at another
 * document.
 */
export const createWorkflowAuth = (scalar: () => AuthState | undefined) => {
  const store = createAuthStore()
  // Cleared here: what Scalar holds must not come back.
  const cleared = new Set<string>()
  const selectionKey = (payload: AnyRecord) => `selected\n${payload.documentName}\n${payload.path ?? ''}\n${payload.method ?? ''}`
  const auth: AuthStore = {
    ...store,
    getAuthSecrets: (documentName, schemeName) =>
      store.getAuthSecrets(documentName, schemeName) ?? (cleared.has(`${documentName}\n${schemeName}`) ? undefined : scalar()?.getAuthSecrets(documentName, schemeName)),
    clearAuthSecrets: (documentName, schemeName) => {
      cleared.add(`${documentName}\n${schemeName}`)
      store.clearAuthSecrets(documentName, schemeName)
    },
    getAuthSelectedSchemas: (payload) => store.getAuthSelectedSchemas(payload) ?? (cleared.has(selectionKey(payload)) ? undefined : scalar()?.getAuthSelectedSchemas(payload)),
    clearAuthSelectedSchemas: (payload) => {
      cleared.add(selectionKey(payload))
      store.clearAuthSelectedSchemas(payload)
    },
  }

  /** The event bus a source's section reports to, handled by Scalar's own mutators as if its document were shown. */
  const eventBusFor = (source: AnyRecord) => {
    const eventBus = createWorkspaceEventBus()
    // A copy: the section may complete a scheme (an authorization URL), and the source is Scalar's.
    const activeDocument = JSON.parse(JSON.stringify({ openapi: source.openapi, asyncapi: source.asyncapi, security: source.security, components: { securitySchemes: source.components?.securitySchemes ?? {} }, servers: source.servers }))
    activeDocument['x-scalar-navigation'] = { name: authNameOf(source) }
    const mutators = generateClientMutators({ workspace: { activeDocument }, auth } as any).active().auth as AnyRecord
    const on = (event: string, mutate: string) => eventBus.on(event as any, (payload: unknown) => void mutators[mutate](payload))
    on('auth:update:active-index', 'updateSelectedAuthTab')
    on('auth:update:security-scheme', 'updateSecurityScheme')
    on('auth:update:selected-scopes', 'updateSelectedScopes')
    on('auth:upsert:scopes', 'upsertScope')
    on('auth:delete:scopes', 'deleteScope')
    on('auth:update:selected-security-schemes', 'updateSelectedSecuritySchemes')
    on('auth:clear:selected-security-schemes', 'clearSelectedSecuritySchemes')
    on('auth:update:security-scheme-secrets', 'updateSecuritySchemeSecrets')
    on('auth:reset:security-scheme-secret', 'resetSecuritySchemeSecret')
    on('auth:clear:security-scheme-secrets', 'clearSecuritySchemeSecrets')
    return eventBus
  }

  return { auth, eventBusFor }
}

export type WorkflowAuth = ReturnType<typeof createWorkflowAuth>

/** The page's: one for every Arazzo document on it. */
export const workflowAuth = createWorkflowAuth(() => getAuthState())
