import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { ChannelTarget } from '@bielu/scalar-arazzo/helpers/resolve-target'
import { type Credentials, scalarCredentials } from '../src/credentials'
import { channelTransport, hubUrl, signalrTransport } from '../src/signalr'
import { type ChannelTransport, isHub, missingParameters, withParameters } from '../src/transports'

type AnyRecord = Record<string, any>

/** A hub connection as the SignalR client gives it, driven by the test. */
class FakeConnection {
  handlers = new Map<string, ((...args: unknown[]) => void)[]>()
  closed: ((error?: Error) => void)[] = []
  invoked: unknown[][] = []
  stopped = false
  constructor(
    readonly url: string,
    readonly options: { accessTokenFactory?: () => string },
  ) {}
  on(method: string, handler: (...args: unknown[]) => void) {
    this.handlers.set(method, [...(this.handlers.get(method) ?? []), handler])
  }
  onclose(callback: (error?: Error) => void) {
    this.closed.push(callback)
  }
  start = () => starting()
  stop = async () => {
    this.stopped = true
    this.closed.forEach((callback) => callback())
  }
  invoke = async (...args: unknown[]) => {
    this.invoked.push(args)
    return invoking()
  }
  push(method: string, ...args: unknown[]) {
    this.handlers.get(method)?.forEach((handler) => handler(...args))
  }
}

let connections: FakeConnection[]
let starting: () => Promise<void>
let invoking: () => Promise<unknown>

vi.mock('@microsoft/signalr', () => ({
  LogLevel: { None: 6 },
  HubConnectionBuilder: class {
    connection!: FakeConnection
    withUrl(url: string, options: AnyRecord) {
      this.connection = new FakeConnection(url, options)
      return this
    }
    configureLogging() {
      return this
    }
    build() {
      connections.push(this.connection)
      return this.connection
    }
  },
}))

const channelRef = { $ref: '#/channels/chat' }
const operation = (target: string, direction: string, more: AnyRecord = {}) => ({ action: 'send', channel: channelRef, bindings: { 'x-signalr': { target, direction, ...more } } })

const rootWith = (operations: AnyRecord, more: AnyRecord = {}): AnyRecord => ({
  asyncapi: '3.0.0',
  'x-scalar-original-source-url': 'https://api.test/asyncapi/realtime.json',
  servers: { hub: { protocol: 'signalr', host: 'hub.test' } },
  channels: { chat: { address: 'chat', bindings: { 'x-signalr': { hub: '/hubs/chat' } } } },
  operations,
  ...more,
})

const root = rootWith({
  said: operation('ReceiveMessage', 'serverToClient'),
  left: operation('UserLeft', 'serverToClient'),
  say: operation('Say', 'clientToServer'),
})

const channelOf = (document: AnyRecord): ChannelTarget => ({ kind: 'channel', identifier: 'chat', sourceName: 'realtime', documentName: 'realtime', channelName: 'chat', channel: document.channels.chat, operation: undefined })
const operationOf = (document: AnyRecord, operationName: string): ChannelTarget => ({ ...channelOf(document), identifier: operationName, operationName, operation: document.operations[operationName] })

const signal = () => new AbortController().signal

beforeEach(() => {
  connections = []
  starting = async () => undefined
  invoking = async () => undefined
  const location = new URL('https://page.test/scalar')
  vi.stubGlobal('location', location)
  vi.stubGlobal('window', { location })
})

describe('credentials of hubs', () => {
  it.each([[['private', 'public']], [['public', 'private']], [['public']]])('go only to the server that asks for them: %j', async (order) => {
    // Arrange
    const document = rootWith(
      {},
      {
        'x-scalar-navigation': { name: 'hub' },
        servers: { inside: { protocol: 'signalr', host: 'private.test', security: [{ $ref: '#/components/securitySchemes/login' }] }, outside: { protocol: 'signalr', host: 'public.test' } },
        channels: { private: { address: 'a', servers: [{ $ref: '#/servers/inside' }] }, public: { address: 'b', servers: [{ $ref: '#/servers/outside' }] } },
        operations: Object.fromEntries(['private', 'public'].map((name) => [name, { action: 'receive', channel: { $ref: `#/channels/${name}` } }])),
        components: { securitySchemes: { login: { type: 'http', scheme: 'bearer' } } },
      },
    )
    const auth = { getAuthSecrets: () => ({ type: 'http', 'x-scalar-secret-token': 't0k' }), getAuthSelectedSchemas: () => undefined }
    const transport = signalrTransport(scalarCredentials(auth))

    // Act
    for (const name of order) {
      await transport.send({ ...operationOf(document, name), channelName: name, channel: document.channels[name] }, document, { header: {}, payload: 1 }, signal())
    }

    // Assert
    expect(connections.map(({ url, options }) => [new URL(url).host, options.accessTokenFactory?.()])).toEqual(order.map((name) => [`${name}.test`, name === 'private' ? 't0k' : undefined]))
  })
})

describe('hubs that take a user and password', () => {
  const documentWith = (...names: string[]) =>
    rootWith(
      { call: { action: 'receive', channel: channelRef } },
      {
        'x-scalar-navigation': { name: 'hub' },
        servers: { hub: { protocol: 'signalr', host: 'hub.test', security: names.map((name) => ({ $ref: `#/components/securitySchemes/${name}` })) } },
        components: { securitySchemes: { basic: { type: 'http', scheme: 'Basic' }, bearer: { type: 'http', scheme: 'bearer' } } },
      },
    )
  const secrets: AnyRecord = { basic: { type: 'http', 'x-scalar-secret-username': 'u', 'x-scalar-secret-password': 'p' }, bearer: { type: 'http', 'x-scalar-secret-token': 't0k' } }
  const auth = { getAuthSecrets: (_: string, name: string) => secrets[name], getAuthSelectedSchemas: () => undefined }

  it.each([[['basic', 'bearer']], [['bearer', 'basic']]])('get the token they take as well: %j', async (names) => {
    // Arrange
    const document = documentWith(...names)

    // Act
    await signalrTransport(scalarCredentials(auth)).send(operationOf(document, 'call'), document, { header: {}, payload: 1 }, signal())

    // Assert
    expect(connections[0]!.options.accessTokenFactory?.()).toBe('t0k')
  })

  it('say that it cannot be sent when they take nothing else', async () => {
    // Arrange
    const document = documentWith('basic')
    starting = async () => {
      throw new Error('401')
    }

    // Act
    const act = signalrTransport(scalarCredentials(auth)).send(operationOf(document, 'call'), document, { header: {}, payload: 1 }, signal())

    // Assert
    await expect(act).rejects.toThrow('(only a bearer token can be sent to a hub, not a user and password)')
  })
})

describe('isHub', () => {
  it('knows a hub by its binding, or by the server it is on', () => {
    const bare = rootWith({}, { channels: { chat: { address: 'chat' } } })
    const earlier = rootWith({}, { servers: {}, channels: { chat: { bindings: { signalr: {} } } } })
    const kafka = rootWith({}, { channels: { chat: { address: 'chat', bindings: { kafka: {} } } } })
    const none = rootWith({}, { servers: { ws: { protocol: 'ws' } }, channels: { chat: { address: 'chat' } } })

    expect([root, bare, earlier, kafka, none].map((document) => isHub(channelOf(document), document))).toEqual([true, true, true, false, false])
  })
})

describe('hubUrl', () => {
  it('is the hub of the binding on the SignalR server', () => {
    expect(hubUrl(channelOf(root), root)).toBe('https://hub.test/hubs/chat')
  })

  it('is the address of the channel without one, where the document came from without a server', () => {
    const document = rootWith({}, { servers: {}, channels: { chat: { address: 'chat', bindings: { 'x-signalr': {} } } } })

    expect(hubUrl(channelOf(document), document)).toBe('https://api.test/chat')
  })

  it("takes the channel's own server over the document's others", () => {
    const document = rootWith({}, {
      servers: { one: { protocol: 'signalr', host: 'one.test' }, two: { protocol: 'signalr', host: 'two.test' } },
      channels: { chat: { address: 'chat', servers: [{ $ref: '#/servers/two' }], bindings: { 'x-signalr': {} } } },
    })

    expect(hubUrl(channelOf(document), document)).toBe('https://two.test/chat')
  })

  it('has the values of the parameters in the path of the hub', () => {
    const document = rootWith({}, { channels: { chat: { address: 'chat', parameters: { room: {} }, bindings: { 'x-signalr': { hub: '/rooms/{room}' } } } } })
    const target = channelOf(document)

    expect(missingParameters(target, document)).toEqual(['room'])
    expect(hubUrl(withParameters(target, document, [{ name: 'room', value: 'a' }]), document)).toBe('https://hub.test/rooms/a')
  })
})

describe('withParameters', () => {
  it.each([
    ['its binding names', { address: 'chat', bindings: { 'x-signalr': { hub: '/rooms/{room}' } } }],
    ['is its address', { address: 'rooms/{room}', bindings: { 'x-signalr': {} } }],
  ])('encodes a value in the path of a hub that %s', (_, channel) => {
    const document = rootWith({}, { channels: { chat: { ...channel, parameters: { room: {} } } } })

    expect(hubUrl(withParameters(channelOf(document), document, [{ name: 'room', value: 'a?b#c/d' }]), document)).toBe('https://hub.test/rooms/a%3Fb%23c%2Fd')
  })

  it('leaves it as it is in the topic of a broker', () => {
    const document = rootWith({}, { channels: { chat: { address: 'rooms.{room}', parameters: { room: {} }, bindings: { kafka: {} } } } })

    expect(withParameters(channelOf(document), document, [{ name: 'room', value: 'a?b' }]).channel!.address).toBe('rooms.a?b')
  })
})

describe('signalrTransport', () => {
  it('keeps what arrives until a step receives it, each message once', async () => {
    const transport = signalrTransport()
    await transport.open(channelOf(root), root, signal())
    connections[0]!.push('ReceiveMessage', { id: 1 })
    connections[0]!.push('ReceiveMessage', { id: 2 })

    const first = await transport.receive(channelOf(root), root, undefined, signal())
    const second = await transport.receive(channelOf(root), root, undefined, signal())

    expect([first, second]).toEqual([{ header: {}, payload: { id: 1 } }, { header: {}, payload: { id: 2 } }])
  })

  it('waits for the message the correlation id is in, and leaves the others', async () => {
    const transport = signalrTransport()
    await transport.open(channelOf(root), root, signal())
    const waiting = transport.receive(channelOf(root), root, 'W-2', signal())
    connections[0]!.push('ReceiveMessage', { data: { caseId: 'W-1' } })
    connections[0]!.push('ReceiveMessage', { data: { caseId: 'W-2' } })

    expect((await waiting).payload).toEqual({ data: { caseId: 'W-2' } })
    expect((await transport.receive(channelOf(root), root, undefined, signal())).payload).toEqual({ data: { caseId: 'W-1' } })
  })

  it('leaves a message it only looks at for the step that receives it', async () => {
    const transport = signalrTransport()
    await transport.open(channelOf(root), root, signal())
    connections[0]!.push('ReceiveMessage', 'hello')

    const seen = await transport.receive(channelOf(root), root, undefined, signal(), new Set())
    const received = await transport.receive(channelOf(root), root, undefined, signal())

    expect([seen.payload, received.payload]).toEqual(['hello', 'hello'])
  })

  it('reads JSON sent as text, and gives several arguments as a list', async () => {
    const transport = signalrTransport()
    await transport.open(channelOf(root), root, signal())
    connections[0]!.push('ReceiveMessage', '{"type":"closed"}')
    connections[0]!.push('ReceiveMessage', 'hello')
    connections[0]!.push('ReceiveMessage', 'ada', 'hello')

    const payloads = []
    for (let i = 0; i < 3; i++) {
      payloads.push((await transport.receive(channelOf(root), root, undefined, signal())).payload)
    }

    expect(payloads).toEqual([{ type: 'closed' }, 'hello', ['ada', 'hello']])
  })

  it("only gives a step that names an operation that operation's messages", async () => {
    const transport = signalrTransport()
    await transport.open(channelOf(root), root, signal())
    connections[0]!.push('ReceiveMessage', 'hello')
    connections[0]!.push('UserLeft', 'ada')

    expect((await transport.receive(operationOf(root, 'left'), root, undefined, signal())).payload).toBe('ada')
  })

  it('has one connection and one handler per method, however many steps use the hub', async () => {
    const transport = signalrTransport()
    await Promise.all([transport.open(channelOf(root), root, signal()), transport.open(operationOf(root, 'said'), root, signal())])
    await transport.send(channelOf(root), root, { header: {}, payload: {} }, signal())

    expect(connections).toHaveLength(1)
    expect([...connections[0]!.handlers].map(([method, handlers]) => [method, handlers.length])).toEqual([['ReceiveMessage', 1], ['UserLeft', 1]])
  })

  it('calls the method of the hub with the payload, or with nothing', async () => {
    const transport = signalrTransport()

    await transport.send(operationOf(root, 'say'), root, { header: {}, payload: { text: 'hi' } }, signal())
    await transport.send(channelOf(root), root, { header: {}, payload: undefined }, signal())

    expect(connections[0]!.invoked).toEqual([['Say', { text: 'hi' }], ['Say']])
  })

  it('fails the step when the method does', async () => {
    invoking = async () => Promise.reject(new Error('HubException: not allowed'))

    await expect(signalrTransport().send(channelOf(root), root, { header: {}, payload: {} }, signal())).rejects.toThrow('not allowed')
  })

  it('says why a method cannot be called or received from', async () => {
    const transport = signalrTransport()
    const several = rootWith({ a: operation('A', 'clientToServer'), b: operation('B', 'clientToServer') })
    const stream = rootWith({ history: operation('History', 'clientToServer', { callType: 'streamInvocation' }) })
    const message = { header: {}, payload: {} }

    await expect(transport.send(channelOf(several), several, message, signal())).rejects.toThrow('several methods to call (A, B): the step has to name an operation')
    await expect(transport.send(channelOf(stream), stream, message, signal())).rejects.toThrow('History, which answers with a stream')
    await expect(transport.send(operationOf(root, 'said'), root, message, signal())).rejects.toThrow('describes no method clients call')
    await expect(transport.open(channelOf(several), several, signal())).rejects.toThrow('describes no method the hub calls')
    expect(connections).toHaveLength(0)
  })

  it('reads the action of an operation without a direction as what the hub does, and its name as the method', async () => {
    const document = rootWith({ Joined: { action: 'send', channel: channelRef }, Join: { action: 'receive', channel: { $ref: '#/channels/chat', '$ref-value': {} } } })
    const transport = signalrTransport()

    await transport.open(channelOf(document), document, signal())
    await transport.send(channelOf(document), document, { header: {}, payload: 'a' }, signal())

    expect([...connections[0]!.handlers.keys()]).toEqual(['Joined'])
    expect(connections[0]!.invoked).toEqual([['Join', 'a']])
  })

  describe('with credentials', () => {
    const granted = (more: Partial<Credentials>): Credentials => ({ header: {}, query: {}, schemes: [], ...more })

    it('gives SignalR the bearer token, and an API key in the query', async () => {
      const transport = signalrTransport(() => granted({ header: { Authorization: 'Bearer abc', 'X-Key': 'k 1' }, query: { api: '2' } }))

      await transport.open(channelOf(root), root, signal())

      expect(connections[0]!.url).toBe('https://hub.test/hubs/chat?api=2&X-Key=k+1')
      expect(connections[0]!.options.accessTokenFactory!()).toBe('abc')
    })

    it('stays connected as the same caller when the credentials change during the run', async () => {
      let token = 'one'
      const transport = signalrTransport(() => granted({ header: { Authorization: `Bearer ${token}` } }))
      await transport.open(channelOf(root), root, signal())
      token = 'two'
      connections[0]!.push('ReceiveMessage', 'hello')

      expect((await transport.receive(channelOf(root), root, undefined, signal())).payload).toBe('hello')
    })

    it('says what is missing when it is turned down, without the credentials in the URL, and asks again', async () => {
      starting = async () => Promise.reject(new Error("Failed at 'https://hub.test/hubs/chat?api=secret': Status code '401'"))
      let answer = granted({ query: { api: 'secret' }, missing: ['bearer', 'sso'] })
      const transport = signalrTransport(() => answer)

      const error = await transport.open(channelOf(root), root, signal()).catch((reason: Error) => reason.message)
      starting = async () => undefined
      answer = granted({ header: { Authorization: 'Bearer new' } })
      await transport.open(channelOf(root), root, signal())

      expect(error).toBe("Cannot connect to https://hub.test/hubs/chat: Failed at 'https://hub.test/hubs/chat': Status code '401' (it asks for bearer or sso)")
      expect(connections[1]!.options.accessTokenFactory!()).toBe('new')
    })

    it('says that a hub takes no user and password', async () => {
      starting = async () => Promise.reject(new Error('401'))

      await expect(signalrTransport(() => granted({ header: { Authorization: 'Basic x' } })).open(channelOf(root), root, signal())).rejects.toThrow('only a bearer token can be sent to a hub')
    })
  })

  it('gives what arrived before the connection closed, then fails with why it did', async () => {
    const transport = signalrTransport()
    await transport.open(channelOf(root), root, signal())
    connections[0]!.push('ReceiveMessage', 'last')
    connections[0]!.closed.forEach((callback) => callback(new Error('Server timeout')))

    expect((await transport.receive(channelOf(root), root, undefined, signal())).payload).toBe('last')
    await expect(transport.receive(channelOf(root), root, undefined, signal())).rejects.toThrow('The connection to https://hub.test/hubs/chat closed: Server timeout')
  })

  it('stops waiting when it is aborted, also for the connection', async () => {
    const controller = new AbortController()
    const transport = signalrTransport()
    await transport.open(channelOf(root), root, signal())
    const receiving = transport.receive(channelOf(root), root, undefined, controller.signal)
    starting = () => new Promise(() => undefined)
    const opening = signalrTransport().open(channelOf(root), root, controller.signal)
    controller.abort(new Error('Stopped'))

    await expect(receiving).rejects.toThrow('Stopped')
    await expect(opening).rejects.toThrow('Stopped')
  })

  it('does not receive from a hub it is not connected to, or whose path lacks a value', async () => {
    const document = rootWith({ said: operation('ReceiveMessage', 'serverToClient') }, { channels: { chat: { parameters: { room: {} }, bindings: { 'x-signalr': { hub: '/rooms/{room}' } } } } })

    await expect(signalrTransport().receive(channelOf(root), root, undefined, signal())).rejects.toThrow('Nothing listens on https://hub.test/hubs/chat')
    await expect(signalrTransport().open(channelOf(document), document, signal())).rejects.toThrow('has no value for room')
  })

  it('disconnects when the run has ended', async () => {
    const transport = signalrTransport()
    await transport.open(channelOf(root), root, signal())

    transport.close!()

    expect(connections[0]!.stopped).toBe(true)
  })
})

describe('channelTransport', () => {
  it('reaches hubs over SignalR and everything else over the bridge, and closes both', async () => {
    const log: string[] = []
    const fake = (name: string): ChannelTransport => ({
      open: async () => void log.push(`${name} open`),
      send: async () => void log.push(`${name} send`),
      receive: async () => (log.push(`${name} receive`), { header: {}, payload: name }),
      close: () => void log.push(`${name} close`),
    })
    const kafka = rootWith({}, { channels: { chat: { address: 'chat', bindings: { kafka: {} } } } })
    const transport = channelTransport(fake('broker'), fake('hub'))

    for (const document of [root, kafka]) {
      await transport.open(channelOf(document), document, signal())
      await transport.send(channelOf(document), document, { header: {}, payload: 1 }, signal())
      await transport.receive(channelOf(document), document, undefined, signal())
    }
    transport.close!()

    expect(log).toEqual(['hub open', 'hub send', 'hub receive', 'broker open', 'broker send', 'broker receive', 'broker close', 'hub close'])
  })
})
