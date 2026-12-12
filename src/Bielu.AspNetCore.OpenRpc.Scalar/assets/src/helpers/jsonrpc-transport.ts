import { stringify } from 'lossless-json'

import type { JsonRpcRequest } from './request'

/** Serializes a request while preserving the numeric tokens entered in the params editor. */
export const serializeRequest = (request: JsonRpcRequest): string => stringify(request) ?? ''

/**
 * Calls a JSON-RPC 2.0 server from the browser: one `POST` per call over HTTP, or one long-lived WebSocket that
 * correlates responses with requests by `id`. The socket and `fetch` are injected, so the transport is tested
 * without a server.
 */

/** A JSON-RPC 2.0 Error Object. */
export type JsonRpcError = { code: number; message: string; data?: unknown }

/** What a call came to. */
export type CallOutcome =
  /** The server answered with a `result`. */
  | { kind: 'result'; result: unknown; response: unknown; durationMs: number; status?: number }
  /** The server answered with an `error`. */
  | { kind: 'error'; error: JsonRpcError; response: unknown; durationMs: number; status?: number }
  /** A notification went out; JSON-RPC sends nothing back for one. */
  | { kind: 'sent'; durationMs: number; status?: number }
  /** No JSON-RPC answer: a network failure, a timeout, a closed socket, or a body that is not a JSON-RPC response. */
  | { kind: 'failure'; message: string; durationMs: number; status?: number; body?: string }

/** Something the server sent over a socket that answers none of the calls waiting on it. */
export type SocketEvent =
  /** A request or notification the server sent (it has a `method`). */
  | { kind: 'notification'; message: { method: string; params?: unknown; id?: unknown } }
  /** A response whose `id` matches no waiting call, such as the `id: null` error for a request the server could not parse. */
  | { kind: 'unmatched'; message: unknown }
  /** Text that is not JSON. */
  | { kind: 'malformed'; text: string }
  /** The socket's state changed. */
  | { kind: 'state'; state: SocketState; reason?: string }

/** The state of a JSON-RPC socket. */
export type SocketState = 'idle' | 'connecting' | 'open' | 'closed'

/** A monotonic clock in milliseconds. */
export type Clock = () => number

const defaultClock: Clock = () => (typeof performance !== 'undefined' ? performance.now() : Date.now())

/** How long a call waits for its response by default. */
export const DEFAULT_TIMEOUT_MS = 30_000

const isRecord = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null && !Array.isArray(value)

const isJsonRpc2 = (value: unknown): value is Record<string, unknown> =>
  isRecord(value) && value.jsonrpc === '2.0'

const isErrorObject = (value: unknown): value is JsonRpcError =>
  isRecord(value) && typeof value.code === 'number' && typeof value.message === 'string'

/**
 * Reads one JSON-RPC response: a `result` or an `error`, or a failure when the value is neither. The `error` wins
 * when a (non-conforming) server sends both.
 */
export const toOutcome = (response: unknown, durationMs: number, status?: number): CallOutcome => {
  if (!isJsonRpc2(response)) {
    return { kind: 'failure', message: 'The response is not a JSON-RPC 2.0 response.', durationMs, status, body: JSON.stringify(response) }
  }
  if ('error' in response) {
    return isErrorObject(response.error)
      ? { kind: 'error', error: response.error, response, durationMs, status }
      : { kind: 'failure', message: 'The response has an error that is not a JSON-RPC Error Object.', durationMs, status, body: JSON.stringify(response) }
  }
  if ('result' in response) {
    return { kind: 'result', result: response.result, response, durationMs, status }
  }
  return { kind: 'failure', message: 'The response is not a JSON-RPC 2.0 response.', durationMs, status, body: JSON.stringify(response) }
}

/** The subset of `fetch` the HTTP transport uses. */
export type FetchLike = (
  url: string,
  init: { method: 'POST'; headers: Record<string, string>; body: string; signal?: AbortSignal },
) => Promise<{ ok: boolean; status: number; statusText?: string; text: () => Promise<string> }>

/** Options for a call over HTTP. */
export type HttpCallOptions = {
  fetch?: FetchLike
  timeoutMs?: number
  now?: Clock
}

/**
 * Sends one request (or notification) as an HTTP `POST` with an `application/json` body. A JSON-RPC response is
 * read whatever the status, since servers often send an error with a 4xx or 5xx; a 2xx with no body is what a
 * notification gets back. Anything else is a failure carrying the status and body. A browser only lets the page
 * read the answer when the server allows it through CORS.
 */
export const callOverHttp = async (url: string, request: JsonRpcRequest, options: HttpCallOptions = {}): Promise<CallOutcome> => {
  const fetchImpl = options.fetch ?? (globalThis.fetch as unknown as FetchLike | undefined)
  const now = options.now ?? defaultClock
  const started = now()
  const elapsed = () => Math.round(now() - started)
  if (!fetchImpl) {
    return { kind: 'failure', message: 'This browser has no fetch.', durationMs: 0 }
  }
  const controller = typeof AbortController !== 'undefined' ? new AbortController() : undefined
  let timedOut = false
  const timer = setTimeout(() => {
    timedOut = true
    controller?.abort()
  }, options.timeoutMs ?? DEFAULT_TIMEOUT_MS)
  try {
    const response = await fetchImpl(url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
      body: serializeRequest(request),
      signal: controller?.signal,
    })
    const text = await response.text()
    const status = response.status
    if (!text.trim()) {
      if (response.ok && request.id === undefined) {
        return { kind: 'sent', durationMs: elapsed(), status }
      }
      return {
        kind: 'failure',
        message: response.ok ? 'The server sent an empty response.' : `HTTP ${status}${response.statusText ? ` ${response.statusText}` : ''}`,
        durationMs: elapsed(),
        status,
        body: text,
      }
    }
    let parsed: unknown
    try {
      parsed = JSON.parse(text)
    } catch {
      return {
        kind: 'failure',
        message: response.ok ? 'The response is not valid JSON.' : `HTTP ${status}${response.statusText ? ` ${response.statusText}` : ''}`,
        durationMs: elapsed(),
        status,
        body: text,
      }
    }
    const durationMs = elapsed()
    const failure = (message: string): CallOutcome => ({
      kind: 'failure',
      message: response.ok ? message : `HTTP ${status}: ${message}`,
      durationMs,
      status,
      body: text,
    })
    if (!isJsonRpc2(parsed)) {
      return failure('The response is not a JSON-RPC 2.0 response.')
    }

    const outcome = toOutcome(parsed, durationMs, status)
    // A server that could not read the request ID can still return a protocol error with a null ID.
    if (outcome.kind === 'error' && parsed.id === null) {
      return outcome
    }
    if (request.id === undefined) {
      return failure('The server returned a response to a notification.')
    }
    if (parsed.id !== request.id) {
      return failure('The response ID does not match the request ID.')
    }

    return outcome.kind === 'failure' ? failure(outcome.message) : outcome
  } catch (error) {
    return {
      kind: 'failure',
      message: timedOut
        ? `No response within ${options.timeoutMs ?? DEFAULT_TIMEOUT_MS} ms.`
        : `The request failed: ${error instanceof Error ? error.message : String(error)}. A server on another origin must allow it through CORS.`,
      durationMs: elapsed(),
    }
  } finally {
    clearTimeout(timer)
  }
}

/** The subset of a browser `WebSocket` the socket transport uses. */
export type SocketLike = {
  readonly readyState: number
  send: (data: string) => void
  close: (code?: number, reason?: string) => void
  onopen: ((event: unknown) => void) | null
  onmessage: ((event: { data: unknown }) => void) | null
  onerror: ((event: unknown) => void) | null
  onclose: ((event: { code?: number; reason?: string }) => void) | null
}

/** Opens a socket to a URL. */
export type SocketFactory = (url: string) => SocketLike

/** Options for a JSON-RPC socket. */
export type SocketOptions = {
  createSocket?: SocketFactory
  timeoutMs?: number
  now?: Clock
  onEvent?: (event: SocketEvent) => void
}

type Pending = { resolve: (outcome: CallOutcome) => void; timer: ReturnType<typeof setTimeout>; started: number }

/** The key a call waits under: the id with its type, so `1` and `"1"` are different calls, as JSON-RPC says. */
const idKey = (id: unknown): string => `${typeof id}:${String(id)}`

/**
 * A JSON-RPC 2.0 connection over one WebSocket, kept open across calls. Each request waits for the response with
 * its `id`, until a timeout or until the socket closes; whatever else the server sends (its own notifications,
 * responses nobody waits for, text that is not JSON) is reported through `onEvent`.
 */
export class JsonRpcSocket {
  readonly url: string
  #socket: SocketLike | undefined
  #state: SocketState = 'idle'
  readonly #pending = new Map<string, Pending>()
  readonly #options: SocketOptions
  #abortConnect: ((error: Error) => void) | undefined
  #connecting: Promise<void> | undefined

  constructor(url: string, options: SocketOptions = {}) {
    this.url = url
    this.#options = options
  }

  /** The socket's state. */
  get state(): SocketState {
    return this.#state
  }

  /** How many calls are waiting for a response. */
  get pendingCount(): number {
    return this.#pending.size
  }

  #now(): number {
    return (this.#options.now ?? defaultClock)()
  }

  #setState(state: SocketState, reason?: string) {
    this.#state = state
    this.#options.onEvent?.({ kind: 'state', state, reason })
  }

  /**
   * Opens the socket, resolving once it is open; rejects when it closes or fails first. Reuses an open socket, and
   * an attempt still opening: every caller waits on the one socket, so none is left waiting on a socket another
   * call replaced. Once that attempt settles, the next call connects afresh.
   */
  connect(): Promise<void> {
    if (this.#state === 'open') {
      return Promise.resolve()
    }
    if (this.#connecting) {
      return this.#connecting
    }
    const attempt = this.#open()
    this.#connecting = attempt
    const settled = () => {
      if (this.#connecting === attempt) {
        this.#connecting = undefined
      }
    }
    attempt.then(settled, settled)
    return attempt
  }

  #open(): Promise<void> {
    const createSocket = this.#options.createSocket ?? ((url: string) => new WebSocket(url) as unknown as SocketLike)
    return new Promise<void>((resolve, reject) => {
      let socket: SocketLike
      try {
        socket = createSocket(this.url)
      } catch (error) {
        this.#setState('closed', error instanceof Error ? error.message : String(error))
        reject(error instanceof Error ? error : new Error(String(error)))
        return
      }
      this.#socket = socket
      this.#abortConnect = reject
      this.#setState('connecting')
      let opened = false
      socket.onopen = () => {
        opened = true
        this.#abortConnect = undefined
        this.#setState('open')
        resolve()
      }
      socket.onmessage = (event) => this.#receive(event.data)
      // A failed socket also closes, and the close says why; the error event alone carries no detail.
      socket.onerror = () => undefined
      socket.onclose = (event) => {
        if (this.#socket !== socket) {
          return
        }
        this.#socket = undefined
        const reason = event?.reason || (event?.code ? `code ${event.code}` : undefined)
        this.#failPending(`The connection closed${reason ? ` (${reason})` : ''} before the response arrived.`)
        this.#setState('closed', reason)
        if (!opened) {
          this.#abortConnect = undefined
          reject(new Error(`Could not connect to ${this.url}${reason ? ` (${reason})` : ''}.`))
        }
      }
    })
  }

  /** Closes the socket; calls still waiting fail. */
  close(): void {
    const socket = this.#socket
    this.#socket = undefined
    this.#failPending('The connection was closed before the response arrived.')
    this.#abortConnect?.(new Error(`The connection to ${this.url} was closed before it opened.`))
    this.#abortConnect = undefined
    this.#connecting = undefined
    if (socket) {
      socket.onopen = socket.onmessage = socket.onerror = socket.onclose = null
      socket.close(1000, 'Closed by the console')
    }
    if (this.#state !== 'idle') {
      this.#setState('closed')
    }
  }

  /**
   * Sends a request and waits for the response with its `id`; a notification (no `id`) resolves as soon as it is
   * sent. Never rejects: a call that gets no answer resolves as a failure saying why. `timeoutMs` is this call's
   * own deadline, since callers sharing the socket can each want their own; it falls back to the socket's.
   */
  call(request: JsonRpcRequest, options: { timeoutMs?: number } = {}): Promise<CallOutcome> {
    const started = this.#now()
    const socket = this.#socket
    if (!socket || this.#state !== 'open') {
      return Promise.resolve({ kind: 'failure', message: 'Not connected. Connect first.', durationMs: 0 })
    }
    if (request.id !== undefined && this.#pending.has(idKey(request.id))) {
      return Promise.resolve({ kind: 'failure', message: `A call with id ${JSON.stringify(request.id)} is still waiting.`, durationMs: 0 })
    }
    try {
      socket.send(serializeRequest(request))
    } catch (error) {
      return Promise.resolve({
        kind: 'failure',
        message: `The request could not be sent: ${error instanceof Error ? error.message : String(error)}`,
        durationMs: 0,
      })
    }
    if (request.id === undefined) {
      return Promise.resolve({ kind: 'sent', durationMs: Math.round(this.#now() - started) })
    }
    const key = idKey(request.id)
    const timeoutMs = options.timeoutMs ?? this.#options.timeoutMs ?? DEFAULT_TIMEOUT_MS
    return new Promise<CallOutcome>((resolve) => {
      const timer = setTimeout(() => {
        this.#pending.delete(key)
        resolve({ kind: 'failure', message: `No response within ${timeoutMs} ms.`, durationMs: Math.round(this.#now() - started) })
      }, timeoutMs)
      this.#pending.set(key, { resolve, timer, started })
    })
  }

  #failPending(message: string) {
    for (const pending of this.#pending.values()) {
      clearTimeout(pending.timer)
      pending.resolve({ kind: 'failure', message, durationMs: Math.round(this.#now() - pending.started) })
    }
    this.#pending.clear()
  }

  #receive(data: unknown) {
    const text = typeof data === 'string' ? data : String(data)
    let parsed: unknown
    try {
      parsed = JSON.parse(text)
    } catch {
      this.#options.onEvent?.({ kind: 'malformed', text })
      return
    }
    // A batch response is an array of responses; each answers its own request.
    for (const message of Array.isArray(parsed) ? parsed : [parsed]) {
      this.#dispatch(message)
    }
  }

  #dispatch(message: unknown) {
    if (isRecord(message) && typeof message.method === 'string') {
      this.#options.onEvent?.({ kind: 'notification', message: message as { method: string; params?: unknown; id?: unknown } })
      return
    }
    const key = isRecord(message) && message.id !== undefined && message.id !== null ? idKey(message.id) : undefined
    const pending = key ? this.#pending.get(key) : undefined
    if (!key || !pending) {
      this.#options.onEvent?.({ kind: 'unmatched', message })
      return
    }
    this.#pending.delete(key)
    clearTimeout(pending.timer)
    pending.resolve(toOutcome(message, Math.round(this.#now() - pending.started)))
  }
}
