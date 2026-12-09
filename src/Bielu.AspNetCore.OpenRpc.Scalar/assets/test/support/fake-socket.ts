import type { SocketLike } from '../../src/helpers/jsonrpc-transport'

/** A WebSocket the test drives: it opens, answers and closes when the test says so, and records what was sent. */
export class FakeSocket implements SocketLike {
  readyState = 0
  readonly sent: string[] = []
  closed = false
  onopen: ((event: unknown) => void) | null = null
  onmessage: ((event: { data: unknown }) => void) | null = null
  onerror: ((event: unknown) => void) | null = null
  onclose: ((event: { code?: number; reason?: string }) => void) | null = null

  constructor(readonly url: string) {}

  send(data: string) {
    if (this.readyState !== 1) {
      throw new Error('not open')
    }
    this.sent.push(data)
  }

  close() {
    this.closed = true
    this.readyState = 3
  }

  /** The requests sent so far, parsed. */
  get requests(): Record<string, unknown>[] {
    return this.sent.map((data) => JSON.parse(data) as Record<string, unknown>)
  }

  open() {
    this.readyState = 1
    this.onopen?.({})
  }

  receive(data: unknown) {
    this.onmessage?.({ data: typeof data === 'string' ? data : JSON.stringify(data) })
  }

  drop(code = 1006, reason = '') {
    this.readyState = 3
    this.onerror?.({})
    this.onclose?.({ code, reason })
  }
}

/** A socket factory that keeps every socket it opens. */
export const fakeSockets = () => {
  const sockets: FakeSocket[] = []
  const createSocket = (url: string) => {
    const socket = new FakeSocket(url)
    sockets.push(socket)
    return socket
  }
  return { sockets, createSocket }
}
