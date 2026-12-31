import { restoreOriginalHeaders } from '@scalar/helpers/http/restore-original-headers'
import { X_SCALAR_COOKIE, X_SCALAR_DATE, X_SCALAR_DNT, X_SCALAR_REFERER, X_SCALAR_USER_AGENT } from '@scalar/helpers/http/scalar-headers'
import { redirectToProxy, shouldUseProxy } from '@scalar/helpers/url/redirect-to-proxy'
import { getAsyncApiDocumentSecurityRequirements } from '@scalar/workspace-store/channel-example'
import { deref, operationParameters, parseJsonPointer, type ChannelTarget, type OperationTarget } from '@bielu/scalar-arazzo/helpers/resolve-target'
import { protocolBinding } from '@bielu/scalar-core'
import type { Credentials, CredentialsProvider } from './credentials'
import type { Exchange } from './evaluate'
import { createInbox, type Inbox } from './inbox'
import { untilStopped } from './until-stopped'

type AnyRecord = Record<string, any>

/** The value of one parameter of a step, filled in. */
export type ParameterValue = { name: string; in?: string; value: unknown }

export type HttpCall = {
  target: OperationTarget
  /** The OpenAPI document the operation is in. */
  root: AnyRecord
  parameters: ParameterValue[]
  body?: unknown
  contentType?: string
  signal: AbortSignal
}

/** Makes a step's HTTP call. Injected into the engine, so tests need no network. */
export type HttpTransport = (call: HttpCall) => Promise<Exchange>

export type ChannelMessage = { header: Record<string, string>; payload: unknown; key?: string }

/** The channels of one run: opened before its first step, so a message sent by an earlier step is not missed. */
export type ChannelTransport = {
  /** Starts listening. Rejects when the channel cannot be reached, which fails the steps that receive from it. */
  open: (target: ChannelTarget, root: AnyRecord, signal: AbortSignal) => Promise<void>
  send: (target: ChannelTarget, root: AnyRecord, message: ChannelMessage, signal: AbortSignal) => Promise<void>
  /** The next message not received yet, answering `correlation` when it is given. With `seen` it is left to be received, and the next one that is not in there yet. */
  receive: (target: ChannelTarget, root: AnyRecord, correlation: unknown, signal: AbortSignal, seen?: Set<unknown>) => Promise<ChannelMessage>
  /** Ends what is still open once the run has ended, however it did. */
  close?: () => void
}

/**
 * The URL of the server a step's document is called at: the one selected in Scalar, else its first. A relative one
 * is relative to where the document was loaded from, as OpenAPI has it.
 */
export const serverOf = (root: AnyRecord): string => {
  const servers = (Array.isArray(root.servers) ? root.servers : []) as AnyRecord[]
  const server = servers.find((candidate) => candidate.url === root['x-scalar-selected-server']) ?? servers[0]
  const url = String(server?.url ?? '/').replace(/\{([^}]+)\}/g, (match, name: string) => server?.variables?.[name]?.default ?? match)
  return new URL(url, new URL(root['x-scalar-original-source-url'] ?? '', location.href)).href
}

/** The server an operation is called at: its own, its path's, or else its document's. */
const serverOfOperation = (root: AnyRecord, target: OperationTarget): string => {
  const pathItem = deref(root, root.paths?.[target.path!]) as AnyRecord | undefined
  const servers = [target.operation?.servers, pathItem?.servers].find((candidate) => Array.isArray(candidate) && candidate.length)
  return serverOf(servers ? { ...root, servers } : root)
}

/** Whether calls to an operation go through the proxy, by its server alone. Only those can carry cookies. */
export const isProxied = (root: AnyRecord, target: OperationTarget, proxyUrl?: string): boolean => shouldUseProxy(proxyUrl, serverOfOperation(root, target).replace(/\/+$/, ''))

/** The content type an operation declares for its body: JSON when that is one of them. */
const declaredContentType = (root: AnyRecord, target: OperationTarget): string | undefined => {
  const types = Object.keys((deref(root, target.operation?.requestBody) as AnyRecord | undefined)?.content ?? {}).filter((type) => !type.includes('*'))
  return types.find((type) => /json/i.test(type)) ?? types[0]
}

/** Where a parameter goes: as the step says, else as the operation declares it. */
const locationOf = (parameter: ParameterValue, declared: { name?: string; in?: string }[]): string =>
  parameter.in ?? declared.find((candidate) => candidate.name === parameter.name)?.in ?? 'query'

/** A header, query parameter or cookie a step sets itself. Without a name it may be any: in a `Cookie` header that is only known during the run. */
export type GivenParameter = {
  in: string
  name?: string
  /** From a `Cookie` header, which a page can't send: a direct call goes without. */
  proxied?: true
}

/** What a step sets itself, by where that goes. */
export const givenParameters = (root: AnyRecord, target: OperationTarget, parameters: ParameterValue[]): GivenParameter[] => {
  const declared = operationParameters(root, target)
  return parameters
    .filter((parameter) => parameter.value !== undefined)
    .flatMap((parameter): GivenParameter[] => {
      const location = locationOf(parameter, declared)
      if (location !== 'header' || parameter.name.toLowerCase() !== 'cookie') {
        return [{ in: location, name: parameter.name }]
      }
      return typeof parameter.value === 'string' ? cookiesOf(parameter.value).map(([name]) => ({ in: 'cookie', name: /^\$|\{\$/.test(name) ? undefined : name, proxied: true })) : [{ in: 'cookie', proxied: true }]
    })
}

/** Whether a header or query parameter is an API key of the document, whoever sets it. */
const isApiKey = (root: AnyRecord, location: 'header' | 'query', name: string): boolean =>
  Object.values((root.components?.securitySchemes ?? {}) as AnyRecord).some((reference) => {
    const scheme = deref(root, reference) as AnyRecord | undefined
    return scheme?.type === 'apiKey' && scheme.in === location && (location === 'header' ? String(scheme.name).toLowerCase() === name.toLowerCase() : scheme.name === name)
  })

/** The content type a body is sent with: the step's, that of a header it sets, or else one the operation takes. */
export const contentTypeOf = ({ target, root, parameters, contentType }: Pick<HttpCall, 'target' | 'root' | 'parameters' | 'contentType'>): string | undefined => {
  const declared = operationParameters(root, target)
  const header = parameters.find((parameter) => parameter.name.toLowerCase() === 'content-type' && parameter.value !== undefined && locationOf(parameter, declared) === 'header')
  return contentType ?? (header && asSimple(header.value)) ?? declaredContentType(root, target)
}

/** Fetches. `shown` is the URL an error may show: without the query, which may hold an API key, or a value filled in. */
const send = async (input: string, init: RequestInit, shown: string, proxied = false): Promise<Response> => {
  try {
    return await fetch(input, init)
  } catch {
    if (init.signal?.aborted) {
      throw init.signal.reason
    }
    // The browser says no more than "Failed to fetch", whichever it was.
    throw new Error(proxied ? `No response for ${shown} from Scalar's proxy: it is not reachable, or does not allow calls from this page (CORS)` : `No response from ${shown}: the server is not reachable, or does not allow calls from this page (CORS)`)
  }
}

const parseBody = (text: string, contentType: string | null): unknown => {
  if (!/json/i.test(contentType ?? '')) {
    return text
  }
  try {
    return JSON.parse(text)
  } catch {
    return text
  }
}

const asField = (value: unknown): string => (typeof value === 'object' && value !== null ? JSON.stringify(value) : String(value))

/** A value in the path or a header. OpenAPI's default for those (`simple`) writes a list with commas. */
const asSimple = (value: unknown, encode: (text: string) => string = (text) => text): string =>
  Array.isArray(value) ? value.map((item) => encode(asField(item))).join(',') : encode(asField(value))

/** The fields of a form body, one per item of a list; a field without a value is left out. */
const fieldsOf = (body: object): [string, string][] =>
  Object.entries(body).flatMap(([name, value]) =>
    (Array.isArray(value) ? value : [value]).filter((item) => item !== undefined).map((item): [string, string] => [name, asField(item)]),
  )

const encodeBody = (body: unknown, contentType: string): BodyInit => {
  if (/x-www-form-urlencoded/i.test(contentType) && body && typeof body === 'object') {
    return new URLSearchParams(fieldsOf(body))
  }
  if (/multipart\/form-data/i.test(contentType) && body && typeof body === 'object') {
    const form = new FormData()
    fieldsOf(body).forEach(([name, value]) => form.append(name, value))
    return form
  }
  return typeof body === 'string' && !/json/i.test(contentType) ? body : JSON.stringify(body)
}

/** What Scalar's own proxies answer instead of the API: the hosted or self-hosted one, and the one in its Aspire container. */
const PROXY_FAILURES = [
  /^(?:request canceled|upstream timeout|DNS failure|network failure|request failed)$/,
  /^(?:Bad Request: The `scalar_url` query parameter |Forbidden: Access to private addresses is not allowed|Loop Detected: The request already passed through the proxy)/,
  /^(?:Proxy error: \w+|An unexpected error occurred while processing the proxy request|The 'scalar_url' parameter must be a valid URL)$/,
]

/**
 * The proxy's own failure, when it answered itself because it did not get the API's response. It has no mark of its own, so
 * this knows the texts of Scalar's proxies, and leaves any other response to be the API's.
 */
const proxyFailure = (response: Response, body: string): string | undefined => {
  // The first is on everything Scalar's hosted proxy passes on from an API, and on none of its own errors.
  if (response.status < 400 || response.headers.has('x-forwarded-host') || !/^text\/plain|^$/i.test(response.headers.get('content-type') ?? '')) {
    return undefined
  }
  const text = body.trim()
  return PROXY_FAILURES.some((failure) => failure.test(text)) ? text : undefined
}

/** The headers a browser doesn't let a page set, and the names Scalar's proxy takes them under. */
const PROXIED_HEADERS = new Map([['cookie', X_SCALAR_COOKIE], ['date', X_SCALAR_DATE], ['dnt', X_SCALAR_DNT], ['referer', X_SCALAR_REFERER], ['user-agent', X_SCALAR_USER_AGENT]])

/** A cookie as it is sent. Refused where it would end up as another one, or as none: encoding it would change what the API gets. */
const cookiePair = (name: string, value: string): string => {
  if (!/^[\x21-\x7e]+$/.test(name) || /[;=]/.test(name) || !/^[\x20-\x7e]*$/.test(value) || value.includes(';')) {
    throw new Error(`The cookie “${name}” cannot be sent: its name or value has a character a cookie cannot hold, such as “;” or one outside ASCII`)
  }
  return `${name}=${value}`
}

/** The cookies in the text of a `Cookie` header. */
const cookiesOf = (header: string): [name: string, value: string][] =>
  header.split(';').map((pair) => {
    const [name = '', ...value] = pair.split('=')
    return [name.trim(), value.join('=').trim()]
  })

/**
 * Calls an operation with `fetch`, from the page, as Scalar's own API client does: through the proxy at `proxyUrl`,
 * when there is one and Scalar would use it for that server. It is sent the `credentials` found for it, except where
 * the step sets that header or parameter itself. `hide` gets the cookies and API keys of each call before it is made, as
 * whatever the API answers or an output copies may repeat them.
 */
export const httpTransport = (credentials?: CredentialsProvider, proxyUrl?: string, hide?: (secrets: string[]) => void): HttpTransport => async ({ target, root, parameters, body, contentType, signal }) => {
  if (!target.path || !target.method) {
    throw new Error('Only operations under paths can be called')
  }
  const server = serverOfOperation(root, target).replace(/\/+$/, '')
  const proxied = isProxied(root, target, proxyUrl)
  const declared = operationParameters(root, target)
  const headers: Record<string, string> = {}
  const path: Record<string, unknown> = {}
  const query: Record<string, unknown> = {}
  const cookies = new Map<string, string>()
  const search = new URLSearchParams()
  for (const parameter of parameters) {
    const location = locationOf(parameter, declared)
    if (parameter.value === undefined) {
      continue
    }
    if (location === 'path') {
      path[parameter.name] = parameter.value
    } else if (location === 'header') {
      headers[parameter.name] = asSimple(parameter.value)
    } else if (location === 'query') {
      query[parameter.name] = parameter.value
      for (const item of Array.isArray(parameter.value) ? parameter.value : [parameter.value]) {
        search.append(parameter.name, asField(item))
      }
    } else if (location === 'cookie' && proxied) {
      cookies.set(parameter.name, asSimple(parameter.value))
    } else {
      throw new Error(`A browser cannot set the ${location} parameter “${parameter.name}”${location === 'cookie' ? ", only Scalar's proxy can, and this call does not go through one" : ''}`)
    }
  }
  const granted = credentials?.(root, target.operation as AnyRecord, proxied, givenParameters(root, target, parameters))
  const secrets: string[] = []
  const ownCookies = Object.keys(headers).find((name) => name.toLowerCase() === 'cookie')
  const own = ownCookies ? cookiesOf(headers[ownCookies]!) : []
  for (const [name, value] of Object.entries(granted?.cookie ?? {})) {
    if (!cookies.has(name) && !own.some(([given]) => given === name)) {
      cookies.set(name, value)
      // One header holds them all.
      secrets.push('Cookie')
    }
  }
  if (cookies.size) {
    // With those of a `Cookie` header the step sets itself, in one: a request has no more.
    const text = [ownCookies && headers[ownCookies], ...[...cookies].map(([name, value]) => cookiePair(name, value))].filter(Boolean).join('; ')
    if (ownCookies) {
      delete headers[ownCookies]
    }
    headers.Cookie = text
  }
  if (cookies.size || own.length) {
    hide?.([...own, ...cookies].map(([, value]) => value))
  }
  for (const [name, value] of Object.entries(granted?.header ?? {})) {
    if (!Object.keys(headers).some((given) => given.toLowerCase() === name.toLowerCase())) {
      headers[name] = value
      secrets.push(name)
    }
  }
  for (const [name, value] of Object.entries(granted?.query ?? {})) {
    if (!search.has(name)) {
      search.append(name, value)
      secrets.push(name)
    }
  }
  const { length: added } = secrets
  // Those the step sets itself are no less secret.
  secrets.push(...Object.keys(headers).filter((name) => !secrets.includes(name) && isApiKey(root, 'header', name)))
  secrets.push(...new Set([...search.keys()].filter((name) => !secrets.includes(name) && isApiKey(root, 'query', name))))
  const keys = [...Object.keys(headers).filter((name) => isApiKey(root, 'header', name)).map((name) => headers[name]!), ...[...search].filter(([name]) => isApiKey(root, 'query', name)).map(([, value]) => value)]
  if (keys.length) {
    hide?.(keys)
  }
  const pathname = target.path.replace(/\{([^}]+)\}/g, (_, name: string) => {
    if (path[name] === undefined || path[name] === null || path[name] === '') {
      throw new Error(`The path parameter “${name}” has no value`)
    }
    return asSimple(path[name], encodeURIComponent)
  })
  const url = `${server}${pathname}${search.size ? `?${search}` : ''}`
  // Without the user and password a server's URL may have.
  const { origin, pathname: basePath } = new URL(server)
  const method = target.method.toUpperCase()
  // One content type, however a header parameter spells its name: fetch would join two into an invalid one.
  const given = Object.keys(headers).find((name) => name.toLowerCase() === 'content-type')
  const type = body === undefined ? undefined : (contentTypeOf({ target, root, parameters, contentType }) ?? 'application/json')
  if (type && given) {
    delete headers[given]
  }
  if (type && !/multipart\/form-data/i.test(type)) {
    headers['Content-Type'] = type
  }
  const sent = proxied ? Object.fromEntries(Object.entries(headers).map(([name, value]) => [PROXIED_HEADERS.get(name.toLowerCase()) ?? name, value])) : headers
  const shown = `${origin}${basePath.replace(/\/+$/, '')}${target.path}`
  const response = await send(
    proxied ? redirectToProxy(proxyUrl, url) : url,
    { method, headers: sent, signal, ...(type ? { body: encodeBody(body, type) } : {}) },
    shown,
    proxied,
  )
  const text = await response.text()
  const failure = proxied ? proxyFailure(response, text) : undefined
  if (failure) {
    // Not the API's answer, so nothing for the success criteria to judge.
    throw new Error(`Scalar's proxy got no response for ${shown}: ${failure} (${response.status})`)
  }
  const missing = granted?.missing
  return {
    ...(secrets.length || missing ? { auth: { schemes: added ? granted!.schemes : [], missing, secrets } } : {}),
    url,
    method,
    statusCode: response.status,
    request: { header: headers, path, query, body },
    response: {
      // As the API sent them: the proxy replaces some.
      header: Object.fromEntries((proxied ? restoreOriginalHeaders(response.headers) : response.headers).entries()),
      body: parseBody(text, response.headers.get('content-type')),
    },
  }
}

/** {@link httpTransport} without credentials: a step sends only what it sets itself. */
export const fetchTransport: HttpTransport = httpTransport()

/** Where `MapScalarBrokerAssets()` serves the broker bridge, on the page's origin. */
export const DEFAULT_BROKER_PATH = '/bielu/scalar/broker'

const SIGNALR = 'signalr'

const BROKER_PROTOCOLS = ['kafka', 'mqtt', 'amqp']

/** The names AsyncAPI servers give the same protocols: over TLS, or of one version. */
const PROTOCOL_VARIANTS = new Map(Object.entries({ 'kafka-secure': 'kafka', mqtts: 'mqtt', 'secure-mqtt': 'mqtt', mqtt5: 'mqtt', amqps: 'amqp' }))

/** The broker protocol a server speaks, as bindings and the bridge name it. */
const protocolOf = (root: AnyRecord, server: unknown): string | undefined => {
  const protocol = (deref(root, server) as AnyRecord | undefined)?.protocol
  return typeof protocol === 'string' ? (PROTOCOL_VARIANTS.get(protocol.toLowerCase()) ?? protocol.toLowerCase()) : undefined
}

/** The broker channel a target stands for: its protocol, and the topic or queue the broker knows it by. */
export const brokerChannel = (target: ChannelTarget, root: AnyRecord): { protocol: string; address: string } | undefined => {
  const bindings = (deref(root, target.channel?.bindings) ?? {}) as AnyRecord
  // A channel that names no servers is on all of the document's.
  const on = target.channel?.servers?.length ? target.channel.servers : Object.values(root.servers ?? {})
  const servers = (on as unknown[]).map((server) => protocolOf(root, server))
  const protocol = BROKER_PROTOCOLS.find((name) => bindings[name] !== undefined) ?? BROKER_PROTOCOLS.find((name) => servers.includes(name))
  if (!protocol) {
    return undefined
  }
  const binding = (bindings[protocol] ?? {}) as AnyRecord
  const named = protocol === 'kafka' ? binding.topic : protocol === 'amqp' ? (binding.queue?.name ?? binding.exchange?.name) : undefined
  return { protocol, address: named || target.channel?.address || target.channelName! }
}

/** The SignalR binding among a channel's, a server's or an operation's: `x-signalr`, or `signalr` in earlier documents. */
export const signalrBinding = (root: AnyRecord, bindings: unknown): AnyRecord | undefined => protocolBinding(deref(root, bindings) as AnyRecord | undefined, SIGNALR)

/** The SignalR servers a channel is on: of its own, or of all the document's when it names none. */
export const signalrServers = (target: ChannelTarget, root: AnyRecord): AnyRecord[] =>
  ((target.channel?.servers?.length ? target.channel.servers : Object.values(root.servers ?? {})) as unknown[])
    .map((server) => deref(root, server) as AnyRecord | undefined)
    .filter((server): server is AnyRecord => protocolOf(root, server) === SIGNALR || signalrBinding(root, server?.bindings) !== undefined)

/** The server a hub is connected to at, and its name among the document's. */
export const hubServer = (target: ChannelTarget, root: AnyRecord): { name?: string; server: AnyRecord } | undefined => {
  const server = signalrServers(target, root)[0]
  if (!server) {
    return undefined
  }
  const content = JSON.stringify(contentOf(root, server))
  return { server, name: channelServers(target, root)?.find((name) => JSON.stringify(contentOf(root, root.servers?.[name])) === content) }
}

/** Whether a channel is a SignalR hub. One that is on a broker as well is reached there. */
export const isHub = (target: ChannelTarget, root: AnyRecord): boolean =>
  !brokerChannel(target, root) && (signalrBinding(root, target.channel?.bindings) !== undefined || signalrServers(target, root).length > 0)

/**
 * Whether the hub calls an operation's method on its clients, rather than they on the hub. AsyncAPI's `action` is what
 * the app itself does, so without a direction in the binding `send` means the hub does.
 */
export const callsClient = (root: AnyRecord, operation: AnyRecord): boolean => {
  const direction = signalrBinding(root, operation.bindings)?.direction
  return direction ? direction === 'serverToClient' : operation.action === 'send'
}

/** What a channel is reached at: the topic or queue of a broker, or the path of a hub. */
export const addressOf = (target: ChannelTarget, root: AnyRecord): string | undefined =>
  brokerChannel(target, root)?.address ?? (isHub(target, root) ? (signalrBinding(root, target.channel?.bindings)?.hub ?? target.channel?.address ?? target.channelName) : undefined)

const PLACEHOLDER = /\{([^{}]+)\}/g

/** The parameters a channel declares for its address, by name. */
const channelParameters = (target: ChannelTarget, root: AnyRecord): Record<string, AnyRecord | undefined> =>
  Object.fromEntries(Object.entries((target.channel?.parameters ?? {}) as AnyRecord).map(([name, parameter]) => [name, deref(root, parameter) as AnyRecord | undefined]))

/** The parameters in a channel's address (or topic, queue or hub path) that have no value yet: it would take `{id}` as it is. */
export const missingParameters = (target: ChannelTarget, root: AnyRecord): string[] => {
  const declared = Object.keys(channelParameters(target, root))
  return [...(addressOf(target, root) ?? '').matchAll(PLACEHOLDER)].map((match) => match[1]!).filter((name) => declared.includes(name))
}

/**
 * A channel with the values of its parameters in its address, and in the topic, queue or hub its bindings name: those
 * `given`, else the ones `located` finds in the message by a parameter's `location`, else their defaults.
 */
export const withParameters = (target: ChannelTarget, root: AnyRecord, given: ParameterValue[], located: (expression: string) => unknown = () => undefined): ChannelTarget => {
  const declared = channelParameters(target, root)
  if (!Object.keys(declared).length) {
    return target
  }
  const values = Object.fromEntries(
    Object.entries(declared).map(([name, parameter]) => [
      name,
      // Arazzo has no location for them; `path` is the one that comes closest.
      [
        given.find((candidate) => candidate.name === name && (candidate.in === undefined || candidate.in === 'path'))?.value,
        typeof parameter?.location === 'string' ? located(parameter.location) : undefined,
        parameter?.default,
      ].find((value) => value !== undefined && value !== null && value !== ''),
    ]),
  )
  const fill = <T>(text: T, encode: (value: string) => string = (value) => value): T =>
    typeof text === 'string' ? (text.replace(PLACEHOLDER, (match, name: string) => (values[name] === undefined ? match : encode(asField(values[name])))) as T) : text
  const bindings = deref(root, target.channel!.bindings) as AnyRecord | undefined
  const { kafka, amqp } = bindings ?? {}
  return {
    ...target,
    channel: {
      ...target.channel,
      // A hub's is part of a URL; a topic or queue is named as it is.
      address: fill(target.channel!.address, isHub(target, root) ? encodeURIComponent : undefined),
      ...(bindings
        ? {
            bindings: {
              ...bindings,
              ...(kafka ? { kafka: { ...kafka, topic: fill(kafka.topic) } } : {}),
              ...(amqp ? { amqp: { ...amqp, queue: amqp.queue && { ...amqp.queue, name: fill(amqp.queue.name) }, exchange: amqp.exchange && { ...amqp.exchange, name: fill(amqp.exchange.name) } } } : {}),
              ...Object.fromEntries([SIGNALR, `x-${SIGNALR}`].filter((name) => bindings[name]).map((name) => [name, { ...bindings[name], hub: fill(bindings[name].hub, encodeURIComponent) }])),
            },
          }
        : {}),
    },
  }
}

/** What a value says, however it is written: with its references resolved, and whatever the order of its properties. */
const contentOf = (root: AnyRecord, value: unknown, inside: unknown[] = []): unknown => {
  const item = deref(root, value)
  if (Array.isArray(item)) {
    return item.map((entry) => contentOf(root, entry, inside))
  }
  if (!item || typeof item !== 'object' || inside.includes(item)) {
    return item && typeof item === 'object' ? null : item
  }
  return Object.entries(item)
    .filter(([, entry]) => entry !== undefined)
    .sort(([a], [b]) => (a < b ? -1 : 1))
    .map(([name, entry]) => [name, contentOf(root, entry, [...inside, item])])
}

/** The names of the document's servers a channel is on: all of them when it names none. `undefined` when there are none to be on. */
const channelServers = (target: ChannelTarget, root: AnyRecord): string[] | undefined => {
  const servers = (root.servers ?? {}) as Record<string, unknown>
  const own = target.channel?.servers as unknown[] | undefined
  if (!own?.length) {
    const all = Object.keys(servers)
    return all.length ? all : undefined
  }
  const contents = (server: unknown) => JSON.stringify(contentOf(root, server))
  const names = own.flatMap((server): unknown[] => {
    const ref = (server as { $ref?: unknown } | null)?.$ref
    return typeof ref === 'string' && ref.startsWith('#/servers/')
      ? [parseJsonPointer(ref.slice(1))[1]]
      : // Resolved already: the server it is a copy of, or every one it may be when some are the same.
        Object.keys(servers).filter((name) => contents(servers[name]) === contents(server))
  })
  return names.filter((name) => name !== undefined).map(String)
}

/** The names of the servers the bridge may reach a channel at: those that speak its broker's protocol. */
const brokerServers = (target: ChannelTarget, root: AnyRecord): string[] => {
  const protocol = brokerChannel(target, root)?.protocol
  return [...new Set(channelServers(target, root) ?? [])].filter((name) => protocol !== undefined && protocolOf(root, root.servers?.[name]) === protocol)
}

type BridgeAccess = { security: Record<string, string[]>[] }

/** What `names`, servers of the document, ask for, in the form of an operation. A hub's credentials, say, are no business of the bridge. */
const accessOfServers = (root: AnyRecord, names: string[]): BridgeAccess => {
  const servers = Object.fromEntries(names.map((name) => [name, root.servers[name]]))
  return { security: getAsyncApiDocumentSecurityRequirements({ ...root, servers } as any) as Record<string, string[]>[] }
}

/**
 * What the bridge may be asked with for a channel: per server it can be on, as only the bridge knows which of them it
 * has a connection to, and what one server asks for doesn't do for another. Together when one of them asks for nothing.
 */
export const bridgeAccess = (target: ChannelTarget, root: AnyRecord): BridgeAccess[] => {
  const names = brokerServers(target, root)
  const each = new Map(names.map((name) => accessOfServers(root, [name])).map((access) => [JSON.stringify(access.security), access]))
  const open = [...each.values()].some(({ security }) => !security.length || security.some((requirement) => !Object.keys(requirement).length))
  return open ? [accessOfServers(root, names)] : [...each.values()]
}

/**
 * The bridge's connection to a broker the channel is on: the one named like its server for that protocol. Rather none
 * than another broker's; only a document without servers leaves nothing to compare, and gets the one connection there is.
 */
const connectionFor = (target: ChannelTarget, root: AnyRecord, protocol: string, connections: { name: string; protocol: string }[]) => {
  const names = channelServers(target, root)
  const candidates = connections.filter((connection) => connection.protocol === protocol)
  // A channel may be on servers of several protocols: the name of its MQTT server says nothing about Kafka.
  const compatible = names?.filter((name) => protocolOf(root, root.servers?.[name]) === protocol)
  const matching = candidates.filter((connection) => compatible?.includes(connection.name))
  if (matching.length === 1) {
    return matching[0]!
  }
  const channel = `channel “${target.channelName ?? target.identifier}”`
  if (!candidates.length) {
    throw new Error(`The broker bridge has no connection for ${protocol}`)
  }
  if (matching.length) {
    throw new Error(`The broker bridge has several connections ${channel} may mean (${matching.map(({ name }) => name).join(', ')}): the channel has to name one server`)
  }
  if (names) {
    // With those of another protocol only when that is all there is, to say what was looked at.
    const listed = compatible?.length ? compatible : names
    throw new Error(`The broker bridge has no ${protocol} connection named like a ${protocol} server of ${channel} (${listed.join(', ') || 'none found in the document'}), only ${candidates.map(({ name }) => name).join(', ')}`)
  }
  if (candidates.length > 1) {
    throw new Error(`The broker bridge has several connections for ${protocol}, and the document has no servers to tell which`)
  }
  return candidates[0]!
}

/** Whether any value inside a payload is `wanted`, compared as text. */
const contains = (value: unknown, wanted: string): boolean =>
  value !== null && typeof value === 'object' ? Object.values(value).some((item) => contains(item, wanted)) : value !== undefined && String(value) === wanted

/** Whether a message answers the request `correlation` identifies: by its key, a header, or a value of its payload. */
export const answers = (message: ChannelMessage, correlation: unknown): boolean => {
  const wanted = String(correlation)
  return message.key === wanted || contains(message.header, wanted) || contains(message.payload, wanted)
}

type Bridged = { channel: string; key?: string | null; headers?: Record<string, string>; payload: string; timestamp: string }

const problem = async (response: Response): Promise<string> => {
  try {
    const body = (await response.json()) as { detail?: string; title?: string }
    return body.detail ?? body.title ?? `HTTP ${response.status}`
  } catch {
    return `HTTP ${response.status}`
  }
}

/** Server-Sent Events off a `fetch` response, one parsed `data` at a time. */
async function* events(response: Response): AsyncGenerator<Bridged> {
  const reader = response.body!.pipeThrough(new TextDecoderStream()).getReader()
  let buffer = ''
  for (let next = await reader.read(); !next.done; next = await reader.read()) {
    const frames = (buffer + next.value).split('\n\n')
    buffer = frames.pop() ?? ''
    for (const frame of frames) {
      const lines = frame.split('\n')
      const data = lines.filter((line) => line.startsWith('data:')).map((line) => line.slice(5)).join('\n')
      if (lines.some((line) => line.startsWith('event:') && line.includes('error'))) {
        throw new Error((JSON.parse(data) as { error: string }).error)
      }
      if (data) {
        yield JSON.parse(data) as Bridged
      }
    }
  }
}

/** The connections of the bridge, and what its clock said when the run began. */
type Connections = { list: { name: string; protocol: string }[]; since: number }

/** The one request for them on behalf of the same servers, which every step that needs them waits for. */
type Discovery = { answer: Promise<Connections>; waiting: number; request: AbortController }

/** What the bridge is called with to be let in. */
type Access = Pick<Credentials, 'header' | 'query'>

type Listener = { ready: Promise<void>; inbox: Inbox<ChannelMessage> }

/**
 * Channels over the server-side broker bridge of `Bielu.AspNetCore.AsyncApi.Scalar.Broker`, since a browser speaks
 * no broker protocol. One tail per channel runs for as long as the run does and keeps what arrives, so a step can
 * receive a message that came in before it was reached, or before the value it is matched on was known.
 *
 * The bridge answers before its consumer has joined, so it has to read from the start of the topic (Kafka's
 * `AutoOffsetReset.Earliest`) for a message sent right away to be seen; what is older than the run is dropped here.
 * Made anew for each run, when it starts.
 */
export const brokerTransport = (basePath = DEFAULT_BROKER_PATH, credentials?: CredentialsProvider): ChannelTransport => {
  const base = new URL(basePath, location.href).href.replace(/\/+$/, '')
  const listeners = new Map<string, Listener>()
  /** When the run began, by the browser's clock: the first channel may only be opened once an earlier step gave its address. */
  const began = Date.now()
  /** By document and what the channel's servers ask for, not by what was entered: that may change while a tail is open. */
  const discoveries = new Map<AnyRecord, Map<string, Discovery>>()

  const entered = (root: AnyRecord, servers: string[]) => {
    const { header = {}, query = {}, missing, chosen } = credentials?.(root, accessOfServers(root, servers)) ?? {}
    return { access: { header, query } as Access, missing, chosen }
  }

  /**
   * What to ask the bridge for its connections with, before it is known which one the channel is on: what was entered
   * for its servers when that is the same, else what the reader selected. Nothing rather than a guess: `undecided` says why.
   */
  const accessToConnections = (root: AnyRecord, servers: string[]): { access: Access; undecided?: string } => {
    const found = servers.map((server) => entered(root, [server])).filter(({ missing }) => !missing)
    const different = new Map(found.map((one) => [JSON.stringify(one.access), one]))
    const [one] = different.size === 1 ? different.values() : found.filter(({ chosen }) => chosen)
    return one
      ? { access: one.access }
      : {
          access: { header: {}, query: {} },
          ...(different.size ? { undecided: `the servers ${servers.join(' and ')} have different credentials. Select one in the Authentication section, or have the channel name one server` } : {}),
        }
  }

  const call = (path: string, { header, query }: Access, init: RequestInit) => {
    const url = new URL(`${base}/${path}`)
    Object.entries(query).forEach(([name, value]) => url.searchParams.set(name, value))
    return send(url.href, Object.keys(header).length ? { ...init, headers: { ...header, ...init.headers } } : init, url.origin + url.pathname)
  }

  const askConnections = async ({ access, undecided }: ReturnType<typeof accessToConnections>, signal: AbortSignal): Promise<Connections> => {
    const response = await call('connections', access, { signal })
    if (undecided && [401, 403].includes(response.status)) {
      throw new Error(`The broker bridge does not say which connections it has without credentials, and ${undecided}`)
    }
    if (!response.ok) {
      throw new Error(`No broker bridge to reach its channel through (${await problem(response)}). The app needs AddScalarBrokerBridge and MapScalarBrokerAssets`)
    }
    const answered = Date.now()
    // The bridge's clock, not the browser's, is the one near the broker's; the header has whole seconds.
    const date = Date.parse(response.headers.get('date') ?? '')
    // What was sent before the bridge was asked, or while it took its time, belongs to the run as well.
    return { list: (await response.json()) as Connections['list'], since: Number.isNaN(date) ? began - 1000 : date - (answered - began) }
  }

  /** The bridge's connections, asked for once on behalf of the same servers. Each step waits for no longer than its own `signal` lets it. */
  const connect = async (target: ChannelTarget, root: AnyRecord, signal: AbortSignal): Promise<Connections> => {
    const servers = brokerServers(target, root)
    const key = JSON.stringify(servers.map((server) => accessOfServers(root, [server]).security))
    const ofDocument = discoveries.get(root) ?? new Map<string, Discovery>()
    discoveries.set(root, ofDocument)
    let shared = ofDocument.get(key)
    if (!shared) {
      const request = new AbortController()
      shared = { answer: askConnections(accessToConnections(root, servers), request.signal), waiting: 0, request }
      ofDocument.set(key, shared)
    }
    let settled = false
    shared.waiting++
    try {
      return await untilStopped(shared.answer.finally(() => (settled = true)), signal)
    } catch (error) {
      // Asked again the next time, rather than failing for good; but not while another step still waits for this one.
      if (ofDocument.get(key) === shared && (settled || shared.waiting === 1)) {
        ofDocument.delete(key)
      }
      throw error
    } finally {
      if (!--shared.waiting && !settled) {
        shared.request.abort(signal.reason)
      }
    }
  }

  const locate = async (target: ChannelTarget, root: AnyRecord, signal: AbortSignal) => {
    const channel = brokerChannel(target, root)
    if (!channel) {
      throw new Error(`The runner cannot reach channel “${target.channelName ?? target.identifier}”: it is not a SignalR hub, nor on a Kafka, MQTT or AMQP broker`)
    }
    const missing = missingParameters(target, root)
    if (missing.length) {
      throw new Error(`The address of channel “${target.channelName ?? target.identifier}” has no value for ${missing.join(', ')}`)
    }
    const { list, since } = await connect(target, root, signal)
    const connection = connectionFor(target, root, channel.protocol, list).name
    // Only what the server of this connection asks for: another one of the channel may be somebody else's.
    const servers = brokerServers(target, root).filter((name) => name === connection)
    return { connection, address: channel.address, since, access: entered(root, servers).access, asked: JSON.stringify(accessOfServers(root, servers).security) }
  }

  /** Who each document reads as from servers that ask for the same, from the first tail on. */
  const readers = new Map<AnyRecord, Map<string, string>>()

  /** Documents share the tail of a channel only when the bridge is asked for it with the same credentials: it may let one read it and not the other. */
  const keyOf = ({ asked, ...located }: { connection: string; address: string; access: Access; asked: string }, root: AnyRecord) => {
    const ofDocument = readers.get(root) ?? new Map<string, string>()
    readers.set(root, ofDocument)
    const reader = ofDocument.get(asked) ?? JSON.stringify([located.access.header, located.access.query])
    ofDocument.set(asked, reader)
    return `${located.connection}\n${located.address}\n${reader}`
  }

  /** Starts the tail of a channel. Settles once the bridge has answered; what arrives after that is kept. */
  const listen = async (listener: Listener, located: { connection: string; address: string; since: number; access: Access }, signal: AbortSignal): Promise<void> => {
    const query = new URLSearchParams({ connection: located.connection, channel: located.address })
    const response = await call(`tail?${query}`, located.access, { signal })
    if (!response.ok || !response.body) {
      throw new Error(`Cannot listen on ${located.address}: ${await problem(response)}`)
    }
    void (async () => {
      try {
        for await (const message of events(response)) {
          if (Date.parse(message.timestamp) >= located.since) {
            listener.inbox.push({ header: message.headers ?? {}, payload: parseBody(message.payload, 'json'), key: message.key ?? undefined })
          }
        }
        throw new Error('the bridge closed the connection')
      } catch (error) {
        listener.inbox.fail(new Error(`Stopped listening on ${located.address}: ${error instanceof Error ? error.message : error}`))
      }
    })()
  }

  return {
    open: async (target, root, signal) => {
      const located = await locate(target, root, signal)
      const key = keyOf(located, root)
      let listener = listeners.get(key)
      if (!listener) {
        listener = { ready: Promise.resolve(), inbox: createInbox() }
        listener.ready = listen(listener, located, signal)
        listeners.set(key, listener)
      }
      // Two steps on one channel share its tail, and both wait for it.
      try {
        await listener.ready
      } catch (error) {
        listeners.delete(key)
        throw error
      }
    },
    send: async (target, root, message, signal) => {
      const { connection, address, access } = await locate(target, root, signal)
      const response = await call('publish', access, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ connection, channel: address, payload: JSON.stringify(message.payload ?? null), key: message.key, headers: message.header }),
        signal,
      })
      if (!response.ok) {
        throw new Error(`Cannot send to ${address}: ${await problem(response)}`)
      }
    },
    receive: async (target, root, correlation, signal, seen) => {
      const located = await locate(target, root, signal)
      const listener = listeners.get(keyOf(located, root))
      if (!listener) {
        throw new Error(`Nothing listens on ${located.address}`)
      }
      return listener.inbox.next((message) => correlation === undefined || answers(message, correlation), signal, seen)
    },
  }
}
