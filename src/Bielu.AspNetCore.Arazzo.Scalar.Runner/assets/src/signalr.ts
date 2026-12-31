import { type HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { deref, parseJsonPointer, type ChannelTarget } from '@bielu/scalar-arazzo/helpers/resolve-target'
import { resolveServerBaseUrl } from '@bielu/scalar-core'
import { type Credentials, type CredentialsProvider, hubAccess, ONLY_BEARER } from './credentials'
import { createInbox, type Inbox } from './inbox'
import { addressOf, answers, callsClient, type ChannelMessage, type ChannelTransport, hubServer, isHub, missingParameters, signalrBinding } from './transports'
import { untilStopped } from './until-stopped'

type AnyRecord = Record<string, any>

const nameOf = (target: ChannelTarget) => `channel “${target.channelName ?? target.identifier}”`

/** The URL of a hub: on the SignalR server the channel is on, else where the document came from. */
export const hubUrl = (target: ChannelTarget, root: AnyRecord): string => {
  const server = hubServer(target, root)?.server
  const base = server?.host ? resolveServerBaseUrl(server.host) : new URL(root['x-scalar-original-source-url'] ?? '', location.href).origin
  return `${base}/${String(addressOf(target, root)).replace(/^\/+/, '')}`
}

type Method = { name: string; toClient: boolean; streams: boolean }

const methodOf = (root: AnyRecord, name: string, operation: AnyRecord): Method => {
  const binding = signalrBinding(root, operation.bindings)
  return {
    name: binding?.target ?? name,
    toClient: callsClient(root, operation),
    streams: binding?.callType === 'streamInvocation',
  }
}

/** The hub methods a step may mean: its operation's, or for a step that names the channel, all of the channel's. */
const methodsOf = (target: ChannelTarget, root: AnyRecord): Method[] => {
  if (target.operation) {
    return [methodOf(root, target.operationName ?? target.identifier, target.operation)]
  }
  return Object.entries((root.operations ?? {}) as AnyRecord).flatMap(([name, node]) => {
    const operation = deref(root, node) as AnyRecord | undefined
    const ref = operation?.channel?.$ref
    const [section, channel] = typeof ref === 'string' ? parseJsonPointer(ref.replace(/^[^#]*#/, '')) : []
    return section === 'channels' && channel === target.channelName ? [methodOf(root, name, operation!)] : []
  })
}

/** The methods the server calls on its clients. */
const received = (target: ChannelTarget, root: AnyRecord): string[] => {
  const names = [...new Set(methodsOf(target, root).filter((method) => method.toClient).map((method) => method.name))]
  if (!names.length) {
    throw new Error(`Nothing to receive: ${nameOf(target)} describes no method the hub calls on its clients`)
  }
  return names
}

/** The one method of the hub a step calls. */
const called = (target: ChannelTarget, root: AnyRecord): string => {
  const methods = methodsOf(target, root).filter((method) => !method.toClient)
  const names = [...new Set(methods.map((method) => method.name))]
  if (names.length !== 1) {
    throw new Error(names.length ? `${nameOf(target)} has several methods to call (${names.join(', ')}): the step has to name an operation` : `Nothing to call: ${nameOf(target)} describes no method clients call on the hub`)
  }
  if (methods.some((method) => method.streams)) {
    throw new Error(`The runner cannot call ${names[0]}, which answers with a stream`)
  }
  return names[0]!
}

/** What a method was called with. Hubs that take or send text often put JSON in it, as Wolverine's does. */
const payloadOf = (args: unknown[]): unknown => {
  const payload = args.length > 1 ? args : args[0]
  if (typeof payload !== 'string') {
    return payload
  }
  try {
    return JSON.parse(payload)
  } catch {
    return payload
  }
}

/** How a hub is let in to: a browser sends no headers on a WebSocket, so SignalR has the token and the rest go in the URL. */
const accessOf = ({ header, query }: Pick<Credentials, 'header' | 'query'>): { token?: string; query: Record<string, string>; refused?: string } => {
  const result: { token?: string; query: Record<string, string>; refused?: string } = { query: { ...query } }
  for (const [name, value] of Object.entries(header)) {
    if (name.toLowerCase() !== 'authorization') {
      // As the SignalR console does.
      result.query[name] = value
    } else if (/^bearer /i.test(value)) {
      result.token = value.slice(7)
    } else {
      result.refused = ONLY_BEARER
    }
  }
  return result
}

/** SignalR may name the URL in an error, and the credentials are in its query. */
const withoutQueries = (text: string): string => text.replace(/\?[^\s'"]*/g, '')

type Hub = { connection: HubConnection; ready: Promise<void>; inbox: Inbox<ChannelMessage & { method: string }>; methods: Set<string> }

/**
 * Channels that are SignalR hubs, over one connection per hub for the whole run: what a step sends (a subscription,
 * say) counts for the steps that receive after it. A connection that drops fails the steps waiting on it rather than
 * coming back, as the hub would have forgotten those subscriptions.
 */
export const signalrTransport = (credentials?: CredentialsProvider): ChannelTransport => {
  const hubs = new Map<string, Hub>()

  /** Who the run connects as, by document and server: until the end, or until it is turned down. A server only gets what it asks for itself. */
  const callers = new Map<AnyRecord, Map<string, Credentials>>()

  const locate = (target: ChannelTarget, root: AnyRecord) => {
    const missing = missingParameters(target, root)
    if (missing.length) {
      throw new Error(`The address of ${nameOf(target)} has no value for ${missing.join(', ')}`)
    }
    const { name, server } = hubServer(target, root) ?? {}
    const at = JSON.stringify([name, server?.host])
    const ofDocument = callers.get(root) ?? new Map<string, Credentials>()
    callers.set(root, ofDocument)
    const access = hubAccess(target, root)
    const caller = ofDocument.get(at) ?? credentials?.(root, access) ?? { header: {}, query: {}, schemes: [] }
    ofDocument.set(at, caller)
    const url = hubUrl(target, root)
    return { url, caller, refused: access.refused, forget: () => ofDocument.delete(at), key: JSON.stringify([url, caller.header, caller.query]) }
  }

  const connect = (target: ChannelTarget, root: AnyRecord): Hub => {
    const { url, caller, key, forget, refused: unsupported } = locate(target, root)
    const known = hubs.get(key)
    if (known) {
      return known
    }
    const { token, query, refused } = accessOf(caller)
    const search = new URLSearchParams(query)
    const connection = new HubConnectionBuilder()
      .withUrl(search.size ? `${url}?${search}` : url, token === undefined ? {} : { accessTokenFactory: () => token })
      // What goes wrong is said on the step.
      .configureLogging(LogLevel.None)
      .build()
    const inbox: Hub['inbox'] = createInbox()
    connection.onclose((error) => inbox.fail(new Error(`The connection to ${url} closed${error ? `: ${withoutQueries(error.message)}` : ''}`)))
    const ready = connection.start().catch((error: unknown) => {
      // Tried again by the next step that needs it, with the credentials there are by then.
      hubs.delete(key)
      forget()
      const reason = refused ?? unsupported ?? (caller.missing ? `it asks for ${caller.missing.join(' or ')}` : undefined)
      throw new Error(`Cannot connect to ${url}: ${withoutQueries(error instanceof Error ? error.message : String(error))}${reason ? ` (${reason})` : ''}`)
    })
    const hub: Hub = { connection, inbox, methods: new Set(), ready }
    hubs.set(key, hub)
    return hub
  }

  return {
    open: async (target, root, signal) => {
      const methods = received(target, root)
      const hub = connect(target, root)
      // Before the connection is there, so nothing the hub sends at once is missed.
      for (const method of methods.filter((name) => !hub.methods.has(name))) {
        hub.methods.add(method)
        hub.connection.on(method, (...args: unknown[]) => hub.inbox.push({ method, header: {}, payload: payloadOf(args) }))
      }
      await untilStopped(hub.ready, signal)
    },
    send: async (target, root, message, signal) => {
      const method = called(target, root)
      const { connection, ready } = connect(target, root)
      await untilStopped(ready, signal)
      // Waits for the method to have run, and fails when it does.
      await untilStopped(connection.invoke(method, ...(message.payload === undefined ? [] : [message.payload])), signal)
    },
    receive: async (target, root, correlation, signal, seen) => {
      const methods = received(target, root)
      const { url, key } = locate(target, root)
      const hub = hubs.get(key)
      if (!hub) {
        throw new Error(`Nothing listens on ${url}`)
      }
      const { method: _method, ...message } = await hub.inbox.next((item) => methods.includes(item.method) && (correlation === undefined || answers(item, correlation)), signal, seen)
      return message
    },
    close: () => {
      for (const { connection } of hubs.values()) {
        // A connection still being made cannot be waited for: the run is over.
        connection.stop().catch(() => undefined)
      }
      hubs.clear()
    },
  }
}

/** Each channel over the transport that reaches it: hubs over SignalR, the rest over the broker bridge. */
export const channelTransport = (broker: ChannelTransport, hubs: ChannelTransport): ChannelTransport => {
  const of = (target: ChannelTarget, root: AnyRecord) => (isHub(target, root) ? hubs : broker)
  return {
    open: (target, root, signal) => of(target, root).open(target, root, signal),
    send: (target, root, message, signal) => of(target, root).send(target, root, message, signal),
    receive: (target, root, correlation, signal, seen) => of(target, root).receive(target, root, correlation, signal, seen),
    close: () => {
      broker.close?.()
      hubs.close?.()
    },
  }
}
