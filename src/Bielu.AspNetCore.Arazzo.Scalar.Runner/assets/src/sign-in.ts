import { authorizeOauth2 } from 'scalar-oauth/oauth'
import { fetchOpenIDConnectDiscovery } from 'scalar-oauth/fetch-openid-connect-discovery'
import { openIDDiscoveryToFlows } from 'scalar-oauth/openid-discovery-to-flows'
import { getSecurityRequirements, getSelectedSecurity, mergeSecurity } from '@scalar/workspace-store/request-example'

import { authNameOf, type Credentials, scalarCredentials, securityOf, type SecuredSource } from './credentials'
import type { WorkflowAuth } from './workflow-auth'

type AnyRecord = Record<string, any>

/** The flows that take the reader to the provider's page, the one to prefer first. */
const POPUP_FLOWS = ['authorizationCode', 'implicit'] as const

/** What can be filled in for a call from the page: not a broker's own credentials, or a client certificate. */
const isEnterable = (scheme?: AnyRecord) =>
  ['http', 'oauth2', 'openIdConnect'].includes(scheme?.type) || (scheme?.type === 'apiKey' && ['header', 'query', 'cookie'].includes(scheme.in))

const requirementsOf = (root: AnyRecord, operation?: AnyRecord) => {
  const { requirements } = securityOf(root)
  return (operation ? getSecurityRequirements(requirements, operation.security) : requirements) as Record<string, string[]>[]
}

/** A document's schemes with what was entered for them, and the ones selected in its Authentication section. */
const securityState = (root: AnyRecord, auth: WorkflowAuth['auth'], options?: AnyRecord) => {
  const authentication = options?.authentication as AnyRecord | undefined
  const documentName = authNameOf(root)
  const { schemes: declared, requirements } = securityOf(root)
  const schemes = mergeSecurity(declared, authentication?.securitySchemes, auth, documentName, options?.oauth2RedirectUri) as AnyRecord
  const selected = getSelectedSecurity(auth.getAuthSelectedSchemas({ type: 'document', documentName }), undefined, requirements, schemes, authentication?.preferredSecurityScheme)
  return { schemes, chosen: (selected.selectedSchemes[selected.selectedIndex] ?? {}) as Record<string, string[]> }
}

/** Whether a bearer token says itself that it is no longer valid. One that can't be read says nothing. */
const isExpired = ({ header }: Credentials) => {
  const payload = /^Bearer [\w-]+\.([\w-]+)\.[\w-]*$/.exec(header.Authorization ?? '')?.[1]
  try {
    const { exp } = JSON.parse(atob(payload!.replace(/-/g, '+').replace(/_/g, '/'))) as { exp?: unknown }
    return typeof exp === 'number' && exp * 1000 <= Date.now()
  } catch {
    return false
  }
}

/** The sources with a call nothing valid was entered for, though something could be. */
export const sourcesToSignIn = (sources: SecuredSource[], auth: WorkflowAuth['auth'], options?: AnyRecord): SecuredSource[] => {
  const credentials = scalarCredentials(auth, options)
  return sources.filter(({ document, operations = [undefined] }) => {
    const { schemes } = securityState(document, auth, options)
    return operations.some((operation) => {
      const entered = credentials(document, operation, true)
      return (entered.missing || isExpired(entered)) && requirementsOf(document, operation).some((requirement) => Object.keys(requirement).every((name) => isEnterable(schemes[name])))
    })
  })
}

/** The single sign-on scheme selected for a source, if it is the only one it needs. */
const singleSignOn = ({ document, operations = [undefined] }: SecuredSource, auth: WorkflowAuth['auth'], options?: AnyRecord) => {
  const { schemes, chosen } = securityState(document, auth, options)
  const [name, ...others] = Object.keys(chosen)
  const scheme = name === undefined ? undefined : schemes[name]
  // Signing in with a scheme no call takes would be for nothing.
  const taken = operations.some((operation) => requirementsOf(document, operation).some((requirement) => Object.keys(requirement).join() === name))
  return name !== undefined && !others.length && taken && ['oauth2', 'openIdConnect'].includes(scheme?.type) ? { name, scheme: scheme as AnyRecord, scopes: chosen[name] ?? [] } : undefined
}

const popupFlow = (scheme: AnyRecord) => {
  const type = POPUP_FLOWS.find((candidate) => scheme.flows?.[candidate])
  return type && { type, flow: scheme.flows[type] as AnyRecord }
}

/**
 * Signs in to `sources` at their provider, in Scalar's popup, and saves the tokens where its Authentication section
 * does. Sources of the same client at the same provider are signed in to once.
 *
 * Returns why it didn't get to all of them, or an empty string when the reader has to enter something first: the
 * selected scheme isn't single sign-on. `undefined` when all are signed in to.
 */
export const signInWithPopup = async (sources: SecuredSource[], { auth, eventBusFor }: WorkflowAuth, options?: AnyRecord): Promise<string | undefined> => {
  const proxyUrl = (options?.proxyUrl as string | undefined) ?? ''
  const customFetch = options?.customFetch as typeof fetch | undefined
  const tokens = new Map<string, { accessToken: string; refreshToken?: string }>()
  let entry = false
  for (const source of sources) {
    const save = (name: string, payload: AnyRecord, overwrite?: boolean) => eventBusFor(source.document).emit('auth:update:security-scheme-secrets', { payload, name, ...(overwrite ? { overwrite } : {}) } as any)
    let selected = singleSignOn(source, auth, options)
    if (selected?.scheme.type === 'openIdConnect' && !popupFlow(selected.scheme) && selected.scheme.openIdConnectUrl) {
      const [error, discovery] = await fetchOpenIDConnectDiscovery(selected.scheme.openIdConnectUrl, proxyUrl, customFetch)
      if (error) {
        return `${source.name}: ${error.message}`
      }
      const flows = openIDDiscoveryToFlows(discovery)
      const pkce = selected.scheme.configuredFlows?.authorizationCode?.['x-usePkce']
      if (flows.authorizationCode && pkce !== undefined) {
        flows.authorizationCode['x-usePkce'] = pkce
      }
      save(selected.name, flows, true)
      selected = singleSignOn(source, auth, options)
    }
    const popup = selected && popupFlow(selected.scheme)
    if (!selected || !popup) {
      entry = true
      continue
    }
    if (!popup.flow['x-scalar-secret-client-id']) {
      return `${source.name}: enter the client ID to sign in with`
    }
    const { type } = popup
    const flow: AnyRecord = { ...popup.flow, 'x-scalar-secret-redirect-uri': popup.flow['x-scalar-secret-redirect-uri'] || location.origin + location.pathname }
    const scopes = selected.scopes.filter((scope) => scope in (flow.scopes ?? {}))
    const server = source.document.servers?.[0] ?? null
    const { 'x-scalar-secret-token': _token, 'x-scalar-secret-refresh-token': _refresh, 'x-scalar-secret-defaults': _defaults, scopes: _scopes, ...provider } = flow
    // Relative URLs are the server's, so then it has to be the same one too.
    const key = JSON.stringify([type, Object.entries(provider).sort(([a], [b]) => a.localeCompare(b)), [...scopes].sort(), server?.url])
    let token = tokens.get(key)
    if (!token) {
      const [error, issued] = await authorizeOauth2({ [type]: flow }, type, scopes, server, proxyUrl, {}, customFetch)
      if (error) {
        return `${source.name}: ${error.message}`
      }
      token = issued
      tokens.set(key, token)
    }
    save(selected.name, {
      type: selected.scheme.type,
      [type]: { 'x-scalar-secret-token': token.accessToken, ...(token.refreshToken ? { 'x-scalar-secret-refresh-token': token.refreshToken } : {}) },
    })
  }
  return entry ? '' : undefined
}
