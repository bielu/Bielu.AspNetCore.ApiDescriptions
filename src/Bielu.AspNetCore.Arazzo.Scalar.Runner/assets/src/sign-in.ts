import { authorizeOauth2 } from 'scalar-oauth/oauth'
import { fetchOpenIDConnectDiscovery } from 'scalar-oauth/fetch-openid-connect-discovery'
import { openIDDiscoveryToFlows } from 'scalar-oauth/openid-discovery-to-flows'
import { getSelectedSecurity, mergeSecurity } from '@scalar/workspace-store/request-example'

import { authNameOf, requirementsOf, requirementsToOffer, scalarCredentials, type SecuredCall, type SecuredSource, securityOf } from './credentials'
import { isProxied, serverOf } from './transports'
import type { WorkflowAuth } from './workflow-auth'

type AnyRecord = Record<string, any>

/** The flows that take the reader to the provider's page, the one to prefer first. */
const POPUP_FLOWS = ['authorizationCode', 'implicit'] as const

/** What can be filled in for a call from the page: not a broker's own credentials, or a client certificate, nor a cookie the call can't carry. */
const isEnterable = (scheme: AnyRecord | undefined, cookies: boolean) =>
  ['http', 'oauth2', 'openIdConnect'].includes(scheme?.type) || (scheme?.type === 'apiKey' && ['header', 'query', ...(cookies ? ['cookie'] : [])].includes(scheme.in))

/** Whether a call can carry cookies, as the call itself will decide. */
const carriesCookies = (root: AnyRecord, { target }: SecuredCall, proxyUrl?: string) => {
  try {
    return !!target && isProxied(root, target, proxyUrl)
  } catch {
    // A server without a valid URL, which the step will say.
    return false
  }
}

/** A source's schemes with what was entered for them, and the ones selected in its Authentication section. */
const securityState = (source: SecuredSource, auth: WorkflowAuth['auth'], options?: AnyRecord) => {
  const authentication = options?.authentication as AnyRecord | undefined
  const documentName = authNameOf(source.document)
  const schemes = mergeSecurity(securityOf(source.document).schemes, authentication?.securitySchemes, auth, documentName, options?.oauth2RedirectUri) as AnyRecord
  const selected = getSelectedSecurity(auth.getAuthSelectedSchemas({ type: 'document', documentName }), undefined, requirementsToOffer(source, schemes), schemes, authentication?.preferredSecurityScheme)
  return { schemes, chosen: (selected.selectedSchemes[selected.selectedIndex] ?? {}) as Record<string, string[]> }
}

/** The sources with a call nothing valid was entered for, though something could be, and what. With `ignoreProxy` the calls don't go through the proxy of the options. */
export const sourcesToSignIn = (sources: SecuredSource[], auth: WorkflowAuth['auth'], options?: AnyRecord, ignoreProxy = false): SecuredSource[] => {
  const credentials = scalarCredentials(auth, options)
  return sources.flatMap((source) => {
    const { document } = source
    const { schemes } = securityState(source, auth, options)
    const needed = (source.calls ?? [{}]).flatMap((call) => {
      const cookies = carriesCookies(document, call, ignoreProxy ? undefined : options?.proxyUrl)
      const entered = credentials(document, call.operation, cookies, call.given)
      return entered.missing || entered.expired ? requirementsOf(document, schemes, call).filter((requirement) => Object.keys(requirement).every((name) => isEnterable(schemes[name], cookies))) : []
    })
    return needed.length ? [{ ...source, needed }] : []
  })
}

/** The single sign-on scheme selected for a source, if it is the only one it needs. */
const singleSignOn = (source: SecuredSource, auth: WorkflowAuth['auth'], options?: AnyRecord) => {
  const { schemes, chosen } = securityState(source, auth, options)
  const [name, ...others] = Object.keys(chosen)
  const scheme = name === undefined ? undefined : schemes[name]
  // Signing in with a scheme no call takes would be for nothing.
  const taking = (source.calls ?? [{}]).flatMap((call) => requirementsOf(source.document, schemes, call).filter((requirement) => Object.keys(requirement).join() === name))
  return name !== undefined && !others.length && taking.length && ['oauth2', 'openIdConnect'].includes(scheme?.type) ? { name, scheme: scheme as AnyRecord, scopes: [...new Set([chosen, ...taking].flatMap((requirement) => requirement[name] ?? []))] } : undefined
}

const isAbsolute = (url: string) => /^[a-z][a-z\d+.-]*:/i.test(url)

/** The server a document's calls go to, for the URLs that are relative to it. As Scalar has it, those extend a relative one. */
const signInServerOf = (root: AnyRecord) => {
  const servers = (Array.isArray(root.servers) ? root.servers : []) as AnyRecord[]
  const declared = servers.find(({ url }) => url === root['x-scalar-selected-server']) ?? servers[0]
  const url = declared && serverOf(root)
  return url ? { url: isAbsolute(declared.url ?? '') ? url : url.replace(/\/*$/, '/') } : null
}

/** Whether a flow has a URL that is relative to the server of the API. */
const isRelative = (flow: AnyRecord) =>
  [flow['x-scalar-secret-auth-url'] ?? flow.authorizationUrl, flow['x-scalar-secret-token-url'] ?? flow.tokenUrl, flow['x-scalar-secret-redirect-uri']].some((url) => url && !isAbsolute(url))

const popupFlow = (scheme: AnyRecord) => {
  const type = POPUP_FLOWS.find((candidate) => scheme.flows?.[candidate])
  return type && { type, flow: scheme.flows[type] as AnyRecord }
}

/**
 * Signs in to `sources` at their provider, in Scalar's popup, and saves the tokens where its Authentication section
 * does. Sources of the same client at the same provider are signed in to once.
 *
 * Returns why it didn't get to all of them, or an empty string when the reader has to enter something first: the
 * selected scheme isn't single sign-on. `undefined` when all are signed in to, or `isCurrent` says it was given up:
 * then nothing more is opened or saved.
 */
export const signInWithPopup = async (sources: SecuredSource[], { auth, eventBusFor }: WorkflowAuth, options?: AnyRecord, isCurrent: () => boolean = () => true): Promise<string | undefined> => {
  const proxyUrl = (options?.proxyUrl as string | undefined) ?? ''
  const customFetch = options?.customFetch as typeof fetch | undefined
  const tokens = new Map<string, { accessToken: string; refreshToken?: string }>()
  let entry = false
  for (const source of sources) {
    const save = (name: string, payload: AnyRecord, overwrite?: boolean) => eventBusFor(source.document).emit('auth:update:security-scheme-secrets', { payload, name, ...(overwrite ? { overwrite } : {}) } as any)
    let selected = singleSignOn(source, auth, options)
    if (selected?.scheme.type === 'openIdConnect' && !popupFlow(selected.scheme) && selected.scheme.openIdConnectUrl) {
      const [error, discovery] = await fetchOpenIDConnectDiscovery(selected.scheme.openIdConnectUrl, proxyUrl, customFetch)
      if (!isCurrent()) {
        return undefined
      }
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
    // The one calls go to. Only relative URLs are the server's, and then a token is for that server alone.
    const server = isRelative(flow) ? signInServerOf(source.document) : null
    const { 'x-scalar-secret-token': _token, 'x-scalar-secret-refresh-token': _refresh, 'x-scalar-secret-defaults': _defaults, scopes: _scopes, ...provider } = flow
    const key = JSON.stringify([type, Object.entries(provider).sort(([a], [b]) => a.localeCompare(b)), [...scopes].sort(), server?.url])
    let token = tokens.get(key)
    if (!token) {
      const [error, issued] = await authorizeOauth2({ [type]: flow }, type, scopes, server, proxyUrl, {}, customFetch)
      if (!isCurrent()) {
        return undefined
      }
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
