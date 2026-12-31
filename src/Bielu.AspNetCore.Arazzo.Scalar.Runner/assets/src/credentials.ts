import { effectiveFailureActions, effectiveSuccessActions } from '@bielu/scalar-arazzo/helpers/actions'
import { getAsyncApiDocumentSecurityRequirements, getAsyncApiSecuritySchemes } from '@scalar/workspace-store/channel-example'
import { buildRequestSecurity, getSecurityRequirements, getSelectedSecurity, mergeSecurity } from '@scalar/workspace-store/request-example'

import { normalizeArazzoDocument } from '@bielu/scalar-arazzo/helpers/normalize'
import { resolveStepTarget, resolveWorkflow } from '@bielu/scalar-arazzo/helpers/resolve-target'
import type { ArazzoDocument, ArazzoWorkflow } from '@bielu/scalar-arazzo/types'

type AnyRecord = Record<string, any>

/** A source description and the document loaded for it. */
export type SecuredSource = {
  name: string
  document: AnyRecord
  /** What is called of it: HTTP operations, or `undefined` for the document as a whole. */
  operations?: (AnyRecord | undefined)[]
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
}

/**
 * Finds the credentials for an operation of `root`, or for the document as a whole without one. `cookies` says whether
 * the call can carry any: a page cannot set them, only Scalar's proxy can.
 */
export type CredentialsProvider = (root: AnyRecord, operation?: AnyRecord, cookies?: boolean) => Credentials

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

/**
 * The sources a run of `workflow` needs credentials for: those with an operation or channel that asks for some,
 * also in the workflows it invokes, goes to or depends on. A step that sets the `Authorization` header itself, say with the token of a
 * sign-in step, needs none.
 */
export const sourcesToAuthorize = (arazzo: ArazzoDocument, workflow: ArazzoWorkflow, documents: AnyRecord): SecuredSource[] => {
  const found = new Map<string, SecuredSource>()
  const visited = new Set<unknown>()
  const setsAuthorization = (parameters: unknown) =>
    Array.isArray(parameters) && parameters.some((parameter) => parameter?.in === 'header' && String(parameter.name).toLowerCase() === 'authorization')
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
      if (!root) {
        continue
      }
      const { requirements } = securityOf(root)
      // The bridge is called for the document as a whole, an HTTP operation for itself.
      const operation = target!.kind === 'operation' && !root.asyncapi ? ((target as AnyRecord).operation as AnyRecord | undefined) : undefined
      const needed = (operation ? getSecurityRequirements(requirements, operation.security) : requirements) as AnyRecord[]
      const own = target!.kind === 'operation' && (setsAuthorization(step.parameters) || setsAuthorization((current as AnyRecord).parameters))
      if (!own && needed.some((requirement) => Object.keys(requirement).length)) {
        const source = found.get(target!.documentName!) ?? { name: target!.sourceName ?? target!.documentName!, document: root, operations: [] }
        source.operations!.push(operation)
        found.set(target!.documentName!, source)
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
  (root, operation, cookies = false) => {
    const { schemes: declared, requirements: ofDocument } = securityOf(root)
    const requirements = (operation ? getSecurityRequirements(ofDocument, operation.security) : ofDocument) as Record<string, string[]>[]
    if (!auth || !requirements.some((requirement) => Object.keys(requirement).length)) {
      return NONE
    }
    const documentName = authNameOf(root)
    const authentication = options?.authentication as AnyRecord | undefined
    const schemes = mergeSecurity(declared, authentication?.securitySchemes, auth as any, documentName)
    const selected = getSelectedSecurity(auth.getAuthSelectedSchemas({ type: 'document', documentName }), undefined, requirements, schemes, authentication?.preferredSecurityScheme)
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
        const result: Credentials = { header: {}, query: {}, schemes: names }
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
    if (requirements.some((requirement) => !Object.keys(requirement).length)) {
      return NONE
    }
    return expired ?? { ...NONE, missing: requirements.map((requirement) => Object.keys(requirement).join(' + ')).map((names) => (needProxy.has(names) ? `${names} (a cookie, which only Scalar's proxy can send)` : names)) }
  }
