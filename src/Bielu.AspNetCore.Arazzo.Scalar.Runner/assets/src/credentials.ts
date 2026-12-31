import { effectiveFailureActions, effectiveSuccessActions } from '@bielu/scalar-arazzo/helpers/actions'
import { getAsyncApiDocumentSecurityRequirements, getAsyncApiSecurityRequirements, getAsyncApiSecuritySchemes } from '@scalar/workspace-store/channel-example'
import { buildRequestSecurity, getSecurityRequirements, getSelectedSecurity, mergeSecurity } from '@scalar/workspace-store/request-example'

import { normalizeArazzoDocument } from '@bielu/scalar-arazzo/helpers/normalize'
import { type ChannelTarget, type OperationTarget, resolveStepTarget, resolveWorkflow } from '@bielu/scalar-arazzo/helpers/resolve-target'
import type { ArazzoDocument, ArazzoWorkflow } from '@bielu/scalar-arazzo/types'
import { parametersOf } from './engine'
import { bridgeAccess, type GivenParameter, givenParameters, hubServer, isHub, isProxied, type ParameterValue } from './transports'

type AnyRecord = Record<string, any>

/** One call of a run, by what it has to be let in to. */
export type SecuredCall = {
  /** What asks for the credentials: the HTTP operation, or the servers of a channel. The document as a whole without one. */
  operation?: AnyRecord
  /** The HTTP operation as it was found, for the server it is called at. */
  target?: OperationTarget
  /** What the step sets itself. */
  given?: GivenParameter[]
}

/** A source description and the document loaded for it. */
export type SecuredSource = {
  name: string
  document: AnyRecord
  /** What is called of it. */
  calls?: SecuredCall[]
  /** The ways in that would do for the calls nothing valid was entered for. */
  needed?: Record<string, string[]>[]
}

/**
 * What the runner reads the credentials of a page from: the part of Scalar's `PluginAuthState` it uses. Plugins get
 * it in `onInit`; whoever renders the workflow can hand over one of its own as the `auth` prop.
 */
export type AuthState = {
  getAuthSecrets: (documentName: string, schemeName: string) => any
  getAuthSelectedSchemas: (payload: any) => any
}

/** What a request is sent with to be let in: headers, query parameters and cookies. */
export type Credentials = {
  header: Record<string, string>
  query: Record<string, string>
  cookie?: Record<string, string>
  /** The names of the security schemes used. */
  schemes: string[]
  /** The schemes the operation asks for, when none of them was filled in. */
  missing?: string[]
  /** The token used says itself that it is no longer valid, and there was nothing better. */
  expired?: boolean
  /** The reader selected these themselves, rather than that they were the ones filled in. */
  chosen?: boolean
}

/**
 * Finds the credentials for an operation of `root`, or for the document as a whole without one. `cookies` says whether
 * the call can carry any: a page cannot set them, only Scalar's proxy can. What is `given` with the call isn't looked for.
 */
export type CredentialsProvider = (root: AnyRecord, operation?: AnyRecord, cookies?: boolean, given?: GivenParameter[]) => Credentials

const NONE: Credentials = { header: {}, query: {}, schemes: [] }

/** UTF-8 first: `btoa` takes no character above U+00FF. */
const base64 = (text: string) => btoa(String.fromCharCode(...new TextEncoder().encode(text)))

/** Whether a bearer token says itself that it is no longer valid. One that can't be read says nothing. */
const isExpired = (token: string) => {
  try {
    const { exp } = JSON.parse(atob(/^[\w-]+\.([\w-]+)\.[\w-]*$/.exec(token)![1]!.replace(/-/g, '+').replace(/_/g, '/'))) as { exp?: unknown }
    return typeof exp === 'number' && exp * 1000 <= Date.now()
  } catch {
    return false
  }
}

/** The name Scalar keeps a document's credentials under. */
export const authNameOf = (root: AnyRecord): string => root['x-scalar-navigation']?.name ?? ''

/**
 * The OAuth flows with the defaults Scalar gives them when it loads an OpenAPI document. It rebuilds one without, as an
 * AsyncAPI document's can be, from its schema, and with that loses the client ID of the configuration.
 */
const withFlowDefaults = (schemes: AnyRecord): AnyRecord =>
  Object.fromEntries(
    Object.entries(schemes).map(([name, scheme]) => [
      name,
      scheme?.type === 'oauth2' && scheme.flows
        ? { ...scheme, flows: Object.fromEntries(Object.entries(scheme.flows as AnyRecord).map(([type, flow]) => [type, flow && typeof flow === 'object' && !('$ref' in flow) ? { refreshUrl: '', ...(type === 'authorizationCode' ? { 'x-usePkce': 'no' } : {}), ...flow } : flow])) }
        : scheme,
    ]),
  )

/** A document's security schemes, and what it asks for unless an operation says otherwise. */
export const securityOf = (root: AnyRecord): { schemes: AnyRecord; requirements: Record<string, string[]>[] } =>
  root.asyncapi
    ? { schemes: withFlowDefaults(getAsyncApiSecuritySchemes(root as any, { operations: {} }) as AnyRecord), requirements: getAsyncApiDocumentSecurityRequirements(root as any) as any }
    : { schemes: withFlowDefaults(root.components?.securitySchemes ?? {}), requirements: root.security ?? [] }

/** Why a hub can't be let in to with what its server asks for. */
export const ONLY_BEARER = 'only a bearer token can be sent to a hub, not a user and password'

/**
 * What the server of a hub asks for, in the form of an operation: another server of the document may ask for something
 * else, or nothing. Without the ways in SignalR has no place for, and `refused` when there is no other.
 */
export const hubAccess = (target: ChannelTarget, root: AnyRecord): { security: Record<string, string[]>[]; refused?: string } => {
  const { name, server } = hubServer(target, root) ?? {}
  const asked = (server ? getAsyncApiSecurityRequirements(root as any, null, server as any, { serverName: name }) : []) as Record<string, string[]>[]
  const { schemes } = securityOf(root)
  const security = asked.filter((requirement) => !Object.keys(requirement).some((scheme) => schemes[scheme]?.type === 'http' && String(schemes[scheme].scheme).toLowerCase() !== 'bearer'))
  return { security, ...(asked.length && !security.length ? { refused: ONLY_BEARER } : {}) }
}

/** Whether a call can carry cookies, as the call itself will decide. */
export const carriesCookies = (root: AnyRecord, { target }: SecuredCall, proxyUrl?: string): boolean => {
  try {
    return !!target && isProxied(root, target, proxyUrl)
  } catch {
    // A server without a valid URL, which the step will say.
    return false
  }
}

/** What of the `given` parameters a call really sends. */
export const sendable = (given: GivenParameter[] = [], cookies: boolean): GivenParameter[] => given.filter((parameter) => cookies || !parameter.proxied)

/** Whether a call already has what a scheme is for. */
const isGiven = (scheme: AnyRecord | undefined, given: GivenParameter[]): boolean => {
  const [location, name] = scheme?.type === 'apiKey' ? [scheme.in, String(scheme.name)] : ['http', 'oauth2', 'openIdConnect'].includes(scheme?.type) ? ['header', 'Authorization'] : []
  return given.some((parameter) => parameter.in === location && (parameter.name === undefined || parameter.name === name || (location === 'header' && parameter.name.toLowerCase() === name!.toLowerCase())))
}

/** The ways in to a call, each without the schemes the call already has the credentials of: `{}` when nothing is left to enter for it. */
export const requirementsOf = (root: AnyRecord, schemes: AnyRecord, { operation, given = [] }: SecuredCall = {}): Record<string, string[]>[] => {
  const { requirements } = securityOf(root)
  const asked = (operation ? getSecurityRequirements(requirements, operation.security) : requirements) as Record<string, string[]>[]
  const left = asked.map((requirement) => Object.fromEntries(Object.entries(requirement).filter(([name]) => !isGiven(schemes[name], given))))
  // An Authorization no scheme is about is a way in the document doesn't tell of.
  const undescribed = isGiven({ type: 'http' }, given) && !asked.some((requirement) => Object.keys(requirement).some((name) => isGiven(schemes[name], [{ in: 'header', name: 'Authorization' }])))
  return undescribed ? [...left, {}] : left
}

const waysWithout = (requirements: Record<string, string[]>[]) => requirements.filter((requirement) => !Object.keys(requirement).length).length

const isOptional = (requirements: Record<string, string[]>[]) => !requirements.length || waysWithout(requirements) > 0

/** What to offer first for a source: what the document says, unless its calls can't do without something else. */
export const requirementsToOffer = ({ document, calls = [], needed: unmet }: SecuredSource, schemes: AnyRecord): Record<string, string[]>[] => {
  const { requirements } = securityOf(document)
  const needed = unmet ?? calls.map((call) => requirementsOf(document, schemes, call)).filter((asked) => !isOptional(asked)).flat()
  const first = isOptional(requirements) ? undefined : Object.keys(requirements[0]!).sort().join('\n')
  return !needed.length || needed.some((requirement) => Object.keys(requirement).sort().join('\n') === first) ? requirements : needed
}

const schemesIn = (requirement: Record<string, string[]> = {}) => Object.keys(requirement).sort().join('\n')

/**
 * The scheme to show and sign in with first for a source: the one selected, unless that is none of what is still needed.
 * A workflow may need several of one document, for the servers of a channel, and the selected one be there already.
 */
export const selectionToOffer = (source: SecuredSource, schemes: AnyRecord, auth: AuthState, preferred?: any) => {
  const selected = getSelectedSecurity(auth.getAuthSelectedSchemas({ type: 'document', documentName: authNameOf(source.document) }), undefined, requirementsToOffer(source, schemes), schemes, preferred)
  const needed = source.needed?.map(schemesIn) ?? []
  if (!needed.length || needed.includes(schemesIn(selected.selectedSchemes[selected.selectedIndex] as Record<string, string[]> | undefined))) {
    return selected
  }
  const at = selected.selectedSchemes.findIndex((requirement: unknown) => needed.includes(schemesIn(requirement as Record<string, string[]>)))
  return at >= 0
    ? { ...selected, selectedIndex: at }
    : { ...selected, selectedIndex: selected.selectedSchemes.length, selectedSchemes: [...selected.selectedSchemes, ...getSelectedSecurity(undefined, undefined, source.needed!.slice(0, 1), schemes).selectedSchemes] }
}

/**
 * The sources a run of `workflow` needs credentials for: those with an operation or channel that asks for some,
 * also in the workflows it invokes, goes to or depends on. A step that sets them itself, say with the token of a
 * sign-in step, needs none; whether it can send a `Cookie` header depends on the `proxyUrl` the calls go through.
 */
export const sourcesToAuthorize = (arazzo: ArazzoDocument, workflow: ArazzoWorkflow, documents: AnyRecord, proxyUrl?: string): SecuredSource[] => {
  const found = new Map<string, SecuredSource>()
  const visited = new Set<unknown>()
  const visit = (document: ArazzoDocument, current: ArazzoWorkflow) => {
    if (visited.has(current)) {
      return
    }
    visited.add(current)
    const follow = (workflowId: string | undefined) => {
      const next = resolveWorkflow(document, workflowId, documents)
      if (next) {
        visit(next.document, next.workflow)
      }
    }
    current.dependsOn?.forEach(follow)
    for (const step of current.steps ?? []) {
      for (const action of [...effectiveSuccessActions(document, current, step), ...effectiveFailureActions(document, current, step)]) {
        follow(action.workflowId)
      }
      const target = resolveStepTarget(document, step, documents)
      if (target?.kind === 'workflow') {
        const other = target.documentName ? normalizeArazzoDocument(documents[target.documentName]) : document
        if (target.workflow && other) {
          visit(other, target.workflow)
        }
        continue
      }
      const root = target?.documentName ? (documents[target.documentName] as AnyRecord | undefined) : undefined
      if (!target || !root) {
        continue
      }
      const calls: SecuredCall[] =
        target.kind === 'operation'
          ? [{ operation: target.operation as AnyRecord | undefined, target, given: givenParameters(root, target, parametersOf(document, current, step, target) as ParameterValue[]) }]
          : target.kind === 'channel'
            ? (isHub(target, root) ? [hubAccess(target, root)] : bridgeAccess(target, root)).map((operation) => ({ operation }))
            : [{}]
      const { schemes } = securityOf(root)
      for (const call of calls) {
        const asked = requirementsOf(root, schemes, { operation: call.operation })
        const own = waysWithout(requirementsOf(root, schemes, { ...call, given: sendable(call.given, carriesCookies(root, call, proxyUrl)) })) > waysWithout(asked)
        if (!own && asked.some((requirement) => Object.keys(requirement).length)) {
          const source = found.get(target.documentName!) ?? { name: target.sourceName ?? target.documentName!, document: root, calls: [] }
          source.calls!.push(call)
          found.set(target.documentName!, source)
        }
      }
    }
  }
  visit(arazzo, workflow)
  return [...found.values()]
}

/**
 * The credentials entered in Scalar's **Authentication** section, chosen as its own Test Request does: from the
 * document the operation is in and never another's, and only for a scheme the operation asks for. An operation that
 * asks for none (a sign-in) is sent none.
 */
export const scalarCredentials =
  (auth: AuthState | undefined, options?: AnyRecord): CredentialsProvider =>
  (root, operation, cookies = false, given = []) => {
    if (!auth) {
      return NONE
    }
    const documentName = authNameOf(root)
    const authentication = options?.authentication as AnyRecord | undefined
    const schemes = mergeSecurity(securityOf(root).schemes, authentication?.securitySchemes, auth as any, documentName)
    const asked = requirementsOf(root, schemes, { operation })
    const requirements = requirementsOf(root, schemes, { operation, given: sendable(given, cookies) })
    // The call may have got in to one of the ways itself: nothing of another is sent along then.
    if (!requirements.some((requirement) => Object.keys(requirement).length) || asked.some((requirement, index) => Object.keys(requirement).length && !Object.keys(requirements[index]!).length)) {
      return NONE
    }
    const selection = auth.getAuthSelectedSchemas({ type: 'document', documentName })
    const selected = getSelectedSecurity(selection, undefined, requirements, schemes, authentication?.preferredSecurityScheme)
    const chosen = (selected.selectedSchemes[selected.selectedIndex] ?? {}) as Record<string, string[]>
    const keyOf = (requirement: Record<string, string[]>) => Object.keys(requirement).sort().join('\n')
    // The selected one when the operation takes it, then any other that was filled in.
    const candidates = [...requirements].sort((a, b) => Number(keyOf(b) === keyOf(chosen)) - Number(keyOf(a) === keyOf(chosen)))
    const needProxy = new Set<string>()
    let expired: Credentials | undefined
    for (const requirement of candidates) {
      const names = Object.keys(requirement)
      const parts = names.map((name) => (schemes[name] ? (buildRequestSecurity([schemes[name] as any])[0] as { in: string; name: string; value: string; format?: string } | undefined) : undefined))
      if (names.length && parts.every((part) => part?.value)) {
        if (!cookies && parts.some((part) => part!.in === 'cookie')) {
          needProxy.add(names.join(' + '))
          continue
        }
        const result: Credentials = { header: {}, query: {}, schemes: names, ...(selection && keyOf(requirement) === keyOf(chosen) ? { chosen: true } : {}) }
        for (const part of parts as { in: string; name: string; value: string; format?: string }[]) {
          const value = part.format === 'basic' ? `Basic ${base64(part.value)}` : part.format === 'bearer' ? `Bearer ${part.value}` : part.value
          if (part.in === 'cookie') {
            result.cookie = { ...result.cookie, [part.name]: value }
          } else {
            result[part.in === 'query' ? 'query' : 'header'][part.name] = value
          }
        }
        if (!parts.some((part) => part!.format === 'bearer' && isExpired(part!.value))) {
          return result
        }
        expired ??= { ...result, expired: true }
      }
    }
    // One that may be left out is no reason to say something is missing.
    if (isOptional(requirements)) {
      return NONE
    }
    return expired ?? { ...NONE, missing: requirements.map((requirement) => Object.keys(requirement).join(' + ')).map((names) => (needProxy.has(names) ? `${names} (a cookie, which only Scalar's proxy can send)` : names)) }
  }
