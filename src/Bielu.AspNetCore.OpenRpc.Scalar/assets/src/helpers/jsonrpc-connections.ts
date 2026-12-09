import { shallowRef, type ShallowRef } from 'vue'

import { JsonRpcSocket, type SocketEvent, type SocketFactory, type SocketState } from './jsonrpc-transport'

/**
 * The page's JSON-RPC sockets, one per server URL, shared by every method's console: connecting from one method
 * connects them all, and a socket stays open across calls until it is disconnected.
 */

/** A socket shared by URL, with its state as Vue state. */
export type SharedConnection = {
  readonly socket: JsonRpcSocket
  readonly state: ShallowRef<SocketState>
  /** Why the socket last closed, when it said. */
  readonly reason: ShallowRef<string | undefined>
  /** Listens to what the server sends that answers no call; returns the function that stops listening. */
  subscribe: (listener: (event: SocketEvent) => void) => () => void
}

const connections = new Map<string, SharedConnection>()

/** The shared connection to a URL, created (not yet connected) on first use. */
export const sharedConnection = (url: string, createSocket?: SocketFactory): SharedConnection => {
  const existing = connections.get(url)
  if (existing) {
    return existing
  }
  const listeners = new Set<(event: SocketEvent) => void>()
  const state = shallowRef<SocketState>('idle')
  const reason = shallowRef<string | undefined>()
  const socket = new JsonRpcSocket(url, {
    createSocket,
    onEvent: (event) => {
      if (event.kind === 'state') {
        state.value = event.state
        reason.value = event.reason
      }
      listeners.forEach((listener) => listener(event))
    },
  })
  const connection: SharedConnection = {
    socket,
    state,
    reason,
    subscribe: (listener) => {
      listeners.add(listener)
      return () => listeners.delete(listener)
    },
  }
  connections.set(url, connection)
  return connection
}

/** Closes and forgets every shared socket. */
export const closeAllConnections = (): void => {
  connections.forEach((connection) => connection.socket.close())
  connections.clear()
}

let lastId = 0

/** The next request id: unique on the page, so responses on a shared socket never answer the wrong console. */
export const nextRequestId = (): number => ++lastId
