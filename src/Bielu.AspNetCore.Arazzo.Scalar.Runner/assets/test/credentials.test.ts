// @vitest-environment happy-dom
import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import ArazzoAuthentication from '../src/ArazzoAuthentication.vue'
import { sourcesToSignIn } from '../src/sign-in'
import { createWorkflowAuth, workflowAuth } from '../src/workflow-auth'
import { scalarCredentials, selectionToOffer, sourcesToAuthorize, type AuthState } from '../src/credentials'
import { brokerTransport, httpTransport } from '../src/transports'

const operation = (security?: unknown) => ({ operationId: 'open', ...(security ? { security } : {}) })
const shop: Record<string, any> = {
  openapi: '3.1.0',
  'x-scalar-navigation': { name: 'shop' },
  'x-scalar-original-source-url': 'http://shop.test/openapi.json',
  security: [{ basic: [] }, { bearer: [] }],
  components: {
    securitySchemes: {
      basic: { type: 'http', scheme: 'basic' },
      bearer: { type: 'http', scheme: 'bearer' },
      key: { type: 'apiKey', in: 'query', name: 'api_key' },
      session: { type: 'apiKey', in: 'cookie', name: 'session' },
    },
  },
}
const basic = { type: 'http', 'x-scalar-secret-username': 'zoë', 'x-scalar-secret-password': 'pw', 'x-scalar-secret-token': '' }
const bearer = { type: 'http', 'x-scalar-secret-username': '', 'x-scalar-secret-password': '', 'x-scalar-secret-token': 't0k' }

/** Scalar's auth state, holding `secrets` for the shop document. */
const stateOf = (secrets: Record<string, unknown>, selected?: unknown, document = 'shop'): AuthState => ({
  getAuthSecrets: (documentName, scheme) => (documentName === document ? secrets[scheme] : undefined),
  getAuthSelectedSchemas: ({ documentName }) => (documentName === document ? selected : undefined),
})

describe('sourcesToAuthorize', () => {
  it('has the sources of the workflows a workflow depends on, also when they depend on each other', () => {
    // Arrange
    const arazzo = {
      arazzo: '1.1.0',
      sourceDescriptions: [{ name: 'shop', url: 'http://shop.test/openapi.json', type: 'openapi' }],
      workflows: [
        { workflowId: 'main', dependsOn: ['init', 'gone'], steps: [] },
        { workflowId: 'init', dependsOn: ['main'], steps: [{ stepId: 'open', operationId: 'open' }] },
      ],
    }
    const documents = { shop: { ...shop, paths: { '/open': { get: operation() } } } }

    // Act
    const result = sourcesToAuthorize(arazzo, arazzo.workflows[0]!, documents)

    // Assert
    expect(result.map((source) => source.name)).toEqual(['shop'])
  })

  it.each(['onSuccess', 'onFailure'])('has the sources of the workflows an action in %s leads to', (when) => {
    // Arrange
    const arazzo = {
      arazzo: '1.1.0',
      sourceDescriptions: [{ name: 'shop', url: 'http://shop.test/openapi.json', type: 'openapi' }],
      workflows: [
        { workflowId: 'main', steps: [{ stepId: 'free', operationId: 'free', [when]: [{ name: 'on', type: when === 'onSuccess' ? 'goto' : 'retry', workflowId: 'helper' }] }] },
        { workflowId: 'helper', dependsOn: ['init'], steps: [] },
        { workflowId: 'init', steps: [{ stepId: 'open', operationId: 'open' }] },
      ],
    } as unknown as Parameters<typeof sourcesToAuthorize>[0]
    const documents = { shop: { ...shop, paths: { '/open': { get: operation() }, '/free': { get: { operationId: 'free', security: [] } } } } }

    // Act
    const result = sourcesToAuthorize(arazzo, arazzo.workflows![0]!, documents)

    // Assert
    expect(result.map((source) => source.name)).toEqual(['shop'])
  })
})

describe('scalarCredentials', () => {
  it('sends the scheme that was filled in, in UTF-8', () => {
    // Act
    const result = scalarCredentials(stateOf({ basic }))(shop, operation())

    // Assert
    expect(result).toEqual({ header: { Authorization: `Basic ${btoa('zo\u00c3\u00ab:pw')}` }, query: {}, schemes: ['basic'] })
  })

  it('prefers the scheme selected in Scalar', () => {
    // Arrange
    const selected = { selectedIndex: 0, selectedSchemes: [{ bearer: [] }] }

    // Act + Assert
    expect(scalarCredentials(stateOf({ basic, bearer }, selected))(shop, operation()).header).toEqual({ Authorization: 'Bearer t0k' })
  })

  it('takes another scheme of the operation when the preselected one is empty', () => {
    // Act + Assert
    expect(scalarCredentials(stateOf({ bearer }))(shop, operation()).schemes).toEqual(['bearer'])
  })

  it.each(['oauth2', 'openIdConnect'])('sends the token an %s sign-in got', (type) => {
    // Arrange: an OpenID Connect scheme declares no flows; Scalar keeps the discovered ones with the secrets.
    const flow = { authorizationUrl: 'https://sso.test/authorize', tokenUrl: 'https://sso.test/token', scopes: {} }
    const scheme = type === 'oauth2' ? { type, flows: { authorizationCode: flow } } : { type, openIdConnectUrl: 'https://sso.test/.well-known/openid-configuration' }
    const secured = { ...shop, security: [{ sso: [] }], components: { securitySchemes: { sso: scheme } } }
    const sso = { type, authorizationCode: { ...flow, 'x-scalar-secret-client-id': 'docs', 'x-scalar-secret-token': 's5o' } }

    // Act
    const signedIn = scalarCredentials(stateOf({ sso }))(secured, operation())
    const signedOut = scalarCredentials(stateOf({}))(secured, operation())

    // Assert
    expect(signedIn).toEqual({ header: { Authorization: 'Bearer s5o' }, query: {}, schemes: ['sso'] })
    expect(signedOut.missing).toEqual(['sso'])
  })

  it('sends nothing to an operation that asks for nothing', () => {
    // Act + Assert
    expect(scalarCredentials(stateOf({ basic }))(shop, operation([]))).toEqual({ header: {}, query: {}, schemes: [] })
  })

  it('never uses the credentials of another document, or of a scheme the operation does not take', () => {
    // Act
    const otherDocument = scalarCredentials(stateOf({ basic }, undefined, 'other'))(shop, operation())
    const otherScheme = scalarCredentials(stateOf({ basic }))(shop, operation([{ key: [] }]))

    // Assert
    expect(otherDocument).toEqual({ header: {}, query: {}, schemes: [], missing: ['basic', 'bearer'] })
    expect(otherScheme).toEqual({ header: {}, query: {}, schemes: [], missing: ['key'] })
  })

  it('reads what the page configures', () => {
    // Act
    const result = scalarCredentials(stateOf({}), { authentication: { securitySchemes: { bearer: { token: 'configured' } } } })(shop, operation([{ bearer: [] }]))

    // Assert
    expect(result.header).toEqual({ Authorization: 'Bearer configured' })
  })

  describe('with an API key in a cookie', () => {
    const session = { type: 'apiKey', 'x-scalar-secret-token': 's3' }

    it('gives it to a call that can carry one', () => {
      // Act + Assert
      expect(scalarCredentials(stateOf({ session }))(shop, operation([{ session: [] }]), true)).toEqual({ header: {}, query: {}, cookie: { session: 's3' }, schemes: ['session'] })
    })

    it('takes another scheme for a call that cannot, or says why it is missing', () => {
      // Act
      const other = scalarCredentials(stateOf({ session, bearer }))(shop, operation([{ session: [] }, { bearer: [] }]))
      const none = scalarCredentials(stateOf({ session }))(shop, operation([{ session: [] }, { bearer: [] }]))

      // Assert
      expect(other.schemes).toEqual(['bearer'])
      expect(none.missing).toEqual(["session (a cookie, which only Scalar's proxy can send)", 'bearer'])
    })
  })

  it('leaves optional security out quietly', () => {
    // Act + Assert
    expect(scalarCredentials(stateOf({}))(shop, operation([{}, { basic: [] }])).missing).toBeUndefined()
  })
})

describe('the transports', () => {
  const fetchMock = vi.fn()
  beforeEach(() => {
    fetchMock.mockReset().mockImplementation(async () => new Response('[{"name":"kafka","protocol":"kafka"}]', { headers: { 'content-type': 'application/json' } }))
    vi.stubGlobal('fetch', fetchMock)
  })
  afterEach(() => vi.unstubAllGlobals())
  const target = { kind: 'operation', path: '/page', method: 'get', operation: operation() } as any
  const signal = new AbortController().signal

  it('adds the credentials to a call, and says which parts are secret', async () => {
    // Act
    const exchange = await httpTransport(scalarCredentials(stateOf({ bearer })))({ target, root: shop, parameters: [], signal })

    // Assert
    expect(fetchMock.mock.calls[0]![1].headers).toEqual({ Authorization: 'Bearer t0k' })
    expect(exchange.auth).toEqual({ schemes: ['bearer'], missing: undefined, secrets: ['Authorization'] })
  })

  it('lets the header a step sets win, however it is spelled', async () => {
    // Act
    const exchange = await httpTransport(scalarCredentials(stateOf({ bearer })))({ target, root: shop, parameters: [{ name: 'authorization', in: 'header', value: 'Bearer own' }], signal })

    // Assert
    expect(fetchMock.mock.calls[0]![1].headers).toEqual({ authorization: 'Bearer own' })
    expect(exchange.auth).toBeUndefined()
  })

  it('puts an API key in the query', async () => {
    // Arrange
    const key = { type: 'apiKey', 'x-scalar-secret-token': 'k&y' }

    // Act
    await httpTransport(scalarCredentials(stateOf({ key })))({ target: { ...target, operation: operation([{ key: [] }]) }, root: shop, parameters: [], signal })

    // Assert
    expect(fetchMock.mock.calls[0]![0]).toBe('http://shop.test/page?api_key=k%26y')
  })

  it('hands an API key in a cookie to the proxy, unless the step sets that cookie', async () => {
    // Arrange
    const session = { type: 'apiKey', 'x-scalar-secret-token': 's3' }
    const transport = httpTransport(scalarCredentials(stateOf({ session })), '/proxy')
    const secured = { ...target, operation: operation([{ session: [] }]) }

    // Act
    const exchange = await transport({ target: secured, root: shop, parameters: [], signal })
    const own = await transport({ target: secured, root: shop, parameters: [{ name: 'session', in: 'cookie', value: 'own' }], signal })

    // Assert
    expect(fetchMock.mock.calls.map(([, init]) => init.headers)).toEqual([{ 'x-scalar-cookie': 'session=s3' }, { 'x-scalar-cookie': 'session=own' }])
    expect(exchange.auth).toEqual({ schemes: ['session'], missing: undefined, secrets: ['Cookie'] })
    expect(own.auth).toBeUndefined()
  })

  it('calls the broker bridge with the credentials of the AsyncAPI document', async () => {
    // Arrange
    const events = {
      asyncapi: '3.0.0',
      'x-scalar-navigation': { name: 'shop' },
      servers: { kafka: { host: 'x', protocol: 'kafka', security: [{ $ref: '#/components/securitySchemes/bearer', '$ref-value': { type: 'http', scheme: 'bearer' } }] } },
      components: { securitySchemes: { bearer: { type: 'http', scheme: 'bearer' } } },
    }
    const channel = { kind: 'channel', channelName: 'page.opened', channel: { address: 'page.opened' } } as any

    // Act
    await brokerTransport('/bridge', scalarCredentials(stateOf({ bearer }))).send(channel, events, { header: {}, payload: 1 }, signal)

    // Assert
    expect(fetchMock.mock.calls.map(([, init]) => init.headers.Authorization)).toEqual(['Bearer t0k', 'Bearer t0k'])
    expect(fetchMock.mock.calls[1]![1].headers['Content-Type']).toBe('application/json')
  })
})

describe('the calls of a workflow', () => {
  const api = {
    openapi: '3.1.0',
    'x-scalar-navigation': { name: 'shop' },
    'x-scalar-original-source-url': 'http://shop.test/openapi.json',
    servers: [{ url: 'https://api.test' }],
    components: {
      securitySchemes: {
        bearer: { type: 'http', scheme: 'bearer' },
        session: { type: 'apiKey', in: 'cookie', name: 'sid' },
        key: { type: 'apiKey', in: 'header', name: 'X-Key' },
        query: { type: 'apiKey', in: 'query', name: 'k' },
      },
    },
  }
  /** What a run would ask for, for one step that calls an operation. */
  const askedFor = (security: Record<string, string[]>[], { step = {}, workflow = {}, more = {}, secrets = {}, proxyUrl = '/proxy', ignoreProxy = false, components = {} }: Record<string, any> = {}) => {
    const document = { ...api, paths: { '/buy': { post: { operationId: 'buy', security, ...more } } } }
    const current = { workflowId: 'main', ...workflow, steps: [{ stepId: 'buy', operationId: 'buy', ...step }] }
    const arazzo = { arazzo: '1.1.0', sourceDescriptions: [{ name: 'shop', url: 'http://shop.test/openapi.json', type: 'openapi' }], components, workflows: [current] } as any
    const sources = sourcesToAuthorize(arazzo, current as any, { shop: document })
    return sourcesToSignIn(sources, createWorkflowAuth(() => stateOf(secrets)).auth, { proxyUrl }, ignoreProxy).map(({ name }) => name)
  }
  const value = '$steps.login.outputs.value'
  const entered = { type: 'apiKey', 'x-scalar-secret-token': 's3' }

  it.each<[string, string, Record<string, unknown>]>([
    ['a token', 'bearer', { step: { parameters: [{ name: 'authorization', in: 'header', value }] } }],
    ['a cookie', 'session', { step: { parameters: [{ name: 'sid', in: 'cookie', value }] } }],
    ['a cookie in a header', 'session', { step: { parameters: [{ name: 'Cookie', in: 'header', value: 'lang=en; sid={$steps.login.outputs.value}' }] } }],
    ['a whole cookie header', 'session', { step: { parameters: [{ name: 'Cookie', in: 'header', value }] } }],
    ['a whole cookie header as an embedded expression', 'session', { step: { parameters: [{ name: 'Cookie', in: 'header', value: '{$steps.login.outputs.value}' }] } }],
    ['a header', 'key', { step: { parameters: [{ name: 'x-key', in: 'header', value }] } }],
    ['a query parameter without a location', 'query', { step: { parameters: [{ name: 'k', value }] } }],
    ['a parameter of the workflow', 'key', { workflow: { parameters: [{ name: 'X-Key', in: 'header', value }] } }],
    ['a reusable parameter', 'key', { step: { parameters: [{ reference: '$components.parameters.key' }] }, components: { parameters: { key: { name: 'X-Key', in: 'header', value } } } }],
  ])('are not asked for what the step sets itself: %s', (_, scheme, options) => {
    // Act + Assert
    expect(askedFor([{ [scheme]: [] }], options)).toEqual([])
  })

  it.each<[string, string, unknown[]]>([
    ['of another name', 'key', [{ name: 'X-Other', in: 'header', value }]],
    ['in another place', 'key', [{ name: 'X-Key', in: 'query', value }]],
    ['of another cookie', 'session', [{ name: 'Cookie', in: 'header', value: 'lang=en' }]],
  ])('are asked for it when the step only sets something %s', (_, scheme, parameters) => {
    // Act + Assert
    expect(askedFor([{ [scheme]: [] }], { step: { parameters } })).toEqual(['shop'])
  })

  it('are asked for the rest when the step sets only one of two schemes, which are sent together', async () => {
    // Arrange
    const both = [{ bearer: [], key: [] }]
    const parameters = [{ name: 'X-Key', in: 'header', value: 'own' }]
    const target = { kind: 'operation', path: '/buy', method: 'post', operation: { security: both } } as any
    const request = vi.fn(async (_url: string, _init: RequestInit) => new Response('{}'))
    vi.stubGlobal('fetch', request)

    // Act
    const exchange = await httpTransport(scalarCredentials(stateOf({ bearer })))({ target, root: api, parameters, signal: new AbortController().signal })

    // Assert
    expect(askedFor(both, { step: { parameters } })).toEqual(['shop'])
    expect(askedFor(both, { step: { parameters }, secrets: { bearer } })).toEqual([])
    vi.unstubAllGlobals()
    expect(request.mock.calls[0]![1].headers).toEqual({ 'X-Key': 'own', Authorization: 'Bearer t0k' })
    expect(exchange.auth?.missing).toBeUndefined()
  })

  it('are sent nothing of one way in when the step takes another itself', async () => {
    // Arrange
    const target = { kind: 'operation', path: '/buy', method: 'post', operation: { security: [{ bearer: [] }, { key: [] }] } } as any
    const request = vi.fn(async (_url: string, _init: RequestInit) => new Response('{}'))
    vi.stubGlobal('fetch', request)

    // Act
    await httpTransport(scalarCredentials(stateOf({ bearer, key: entered })))({ target, root: api, parameters: [{ name: 'Authorization', in: 'header', value: 'Bearer own' }], signal: new AbortController().signal })

    // Assert
    vi.unstubAllGlobals()
    expect(request.mock.calls[0]![1].headers).toEqual({ Authorization: 'Bearer own' })
  })

  it.each<[string, Record<string, unknown>, string[]]>([
    ['goes through the proxy', {}, []],
    ['ignores the proxy', { ignoreProxy: true }, ['shop']],
    ['has no proxy', { proxyUrl: '' }, ['shop']],
    ['goes to a local server of its own', { proxyUrl: 'https://proxy.example.com', more: { servers: [{ url: 'http://localhost:5000' }] } }, ['shop']],
  ])('count a cookie that was entered only when the call can carry it: it %s', (_, options, expected) => {
    // Act + Assert
    expect(askedFor([{ session: [] }, { bearer: [] }], { secrets: { session: entered }, ...options })).toEqual(expected)
  })

  it.each<[string, Record<string, unknown>, boolean]>([
    ['through the proxy', {}, true],
    ['past the proxy', { ignoreProxy: true }, false],
    ['without a proxy', { proxyUrl: '' }, false],
    ['to a local server of its own', { proxyUrl: 'https://proxy.example.com', more: { servers: [{ url: 'http://localhost:5000' }] } }, false],
  ])('go by the Cookie header of a step only when it is sent: %s', async (_, options, sent) => {
    // Arrange
    const security = [{ session: [] }, { bearer: [] }]
    const parameters = [{ name: 'Cookie', in: 'header', value: 'sid=own' }]
    const { proxyUrl = '/proxy', ignoreProxy, more = {} } = options as Record<string, any>
    const target = { kind: 'operation', path: '/buy', method: 'post', operation: { security, ...more } } as any
    const request = vi.fn(async (_url: string, _init: RequestInit) => new Response('{}'))
    vi.stubGlobal('fetch', request)

    // Act
    const asked = askedFor(security, { step: { parameters }, ...options })
    await httpTransport(scalarCredentials(stateOf({ bearer })), ignoreProxy ? undefined : proxyUrl)({ target, root: api, parameters, signal: new AbortController().signal })

    // Assert
    vi.unstubAllGlobals()
    expect(asked).toEqual(sent ? [] : ['shop'])
    expect((request.mock.calls[0]![1].headers as Record<string, string>).Authorization).toBe(sent ? undefined : 'Bearer t0k')
  })

  it('are not asked for a cookie they cannot carry when there is nothing else', () => {
    // Act + Assert
    expect(askedFor([{ session: [] }], { ignoreProxy: true })).toEqual([])
    expect(askedFor([{ session: [] }])).toEqual(['shop'])
  })
})

describe('the bridge', () => {
  const secured = (name: string) => ({ security: [{ $ref: `#/components/securitySchemes/${name}` }] })
  const events = {
    asyncapi: '3.0.0',
    'x-scalar-navigation': { name: 'shop' },
    servers: { live: { host: 'x', protocol: 'signalr', ...secured('hub') }, east: { host: 'y', protocol: 'kafka', ...secured('east') }, west: { host: 'z', protocol: 'kafka' } },
    components: { securitySchemes: { hub: { type: 'http', scheme: 'bearer' }, east: { type: 'http', scheme: 'bearer' } } },
  }
  const on = (server: string) => ({ kind: 'channel', identifier: 'orders', channelName: 'orders', channel: { address: 'orders', servers: [{ $ref: `#/servers/${server}` }] } }) as any
  const token = (value: string) => ({ type: 'http', 'x-scalar-secret-token': value })

  it('is called with what the server of the channel asks for, also to receive, and not with that of a hub', async () => {
    // Arrange
    const signal = new AbortController().signal
    const calls: [string, string | undefined][] = []
    vi.stubGlobal('fetch', async (url: string, init: RequestInit) => {
      const { pathname, searchParams } = new URL(url)
      calls.push([`${pathname.split('/').pop()} ${searchParams.get('connection') ?? ''}`.trim(), (init.headers as Record<string, string> | undefined)?.Authorization])
      return pathname.endsWith('/connections') ? new Response('[{"name":"east","protocol":"kafka"},{"name":"west","protocol":"kafka"}]') : new Response(new ReadableStream())
    })
    const transport = brokerTransport('/bridge', scalarCredentials(stateOf({ hub: token('hub'), east: token('east') })))

    // Act
    await transport.open(on('west'), events, signal)
    await transport.open(on('east'), events, signal)
    await transport.send(on('west'), events, { header: {}, payload: 1 }, signal)

    // Assert
    vi.unstubAllGlobals()
    expect(calls).toEqual([
      ['connections', undefined],
      ['tail west', undefined],
      ['connections', 'Bearer east'],
      ['tail east', 'Bearer east'],
      ['publish', undefined],
    ])
  })
})

describe('the bridge, for a channel on servers with different credentials', () => {
  const secured = (name: string) => ({ host: name, protocol: 'kafka', security: [{ $ref: `#/components/securitySchemes/${name}` }] })
  const eventsWith = (servers: Record<string, unknown>): Record<string, any> => ({
    asyncapi: '3.0.0',
    'x-scalar-navigation': { name: 'shop' },
    'x-scalar-original-source-url': 'http://shop.test/asyncapi.json',
    servers,
    channels: { orders: { address: 'orders' } },
    operations: { onOrder: { action: 'receive', channel: { $ref: '#/channels/orders' } } },
    components: { securitySchemes: { east: { type: 'http', scheme: 'bearer' }, west: { type: 'http', scheme: 'bearer' } } },
  })
  const both = eventsWith({ east: secured('east'), west: secured('west') })
  const channel = { kind: 'channel', identifier: 'orders', channelName: 'orders', channel: { address: 'orders' } } as any
  const token = (value: string) => ({ type: 'http', 'x-scalar-secret-token': value })
  const entered = { east: token('e'), west: token('w') }
  const selecting = (name: string) => ({ selectedIndex: 0, selectedSchemes: [{ [name]: [] }] })
  const signal = new AbortController().signal
  const calls: [string, string | undefined][] = []
  /** A bridge with only a connection to `west`, whose list `allowed` may see: anyone, when there are none. */
  const bridge = (allowed: string[] = []) => {
    calls.length = 0
    vi.stubGlobal('fetch', async (url: string, init: RequestInit) => {
      const path = new URL(url).pathname.split('/').pop()!
      const authorization = (init.headers as Record<string, string> | undefined)?.Authorization
      calls.push([path, authorization])
      return path === 'tail'
        ? new Response(new ReadableStream())
        : allowed.length && !allowed.includes(authorization ?? '')
          ? new Response(null, { status: 401 })
          : new Response('[{"name":"west","protocol":"kafka"}]')
    })
  }
  afterEach(() => vi.unstubAllGlobals())

  it.each<[string, Record<string, any>, Record<string, unknown>, string | undefined, string | undefined, string | undefined]>([
    ['nothing while it is not known which', both, entered, undefined, undefined, 'Bearer w'],
    ['the selected ones first', both, entered, 'east', 'Bearer e', 'Bearer w'],
    ['the only ones there are', both, { west: entered.west }, undefined, 'Bearer w', 'Bearer w'],
    ['the only ones there are, but not to the connection of another server', both, { east: entered.east }, undefined, 'Bearer e', undefined],
    ['none to a server that needs none', eventsWith({ east: secured('east'), west: { host: 'west', protocol: 'kafka' } }), entered, undefined, undefined, undefined],
  ])('is sent %s', async (_, events, secrets, selected, discovery, connection) => {
    // Arrange
    bridge()
    const transport = brokerTransport('/bridge', scalarCredentials(stateOf(secrets, selected && selecting(selected))))

    // Act
    await transport.open(channel, events, signal)
    await transport.send(channel, events, { header: {}, payload: 1 }, signal)

    // Assert
    expect(calls).toEqual([['connections', discovery], ['tail', connection], ['publish', connection]])
  })

  it('says to select one when the bridge lists nothing without, and sends no token it would have to guess', async () => {
    // Arrange
    bridge(['Bearer w'])
    const open = (selected?: string) => brokerTransport('/bridge', scalarCredentials(stateOf(entered, selected && selecting(selected)))).open(channel, both, signal)

    // Act
    const refused = await open().catch((error: Error) => error.message)
    const guessed = [...calls]
    await open('west')

    // Assert
    expect(refused).toBe('The broker bridge does not say which connections it has without credentials, and the servers east and west have different credentials. Select one in the Authentication section, or have the channel name one server')
    expect(guessed).toEqual([['connections', undefined]])
    expect(calls.slice(1)).toEqual([['connections', 'Bearer w'], ['tail', 'Bearer w']])
  })

  it('needs those of each server entered, and offers the one still missing whatever is selected', () => {
    // Arrange
    const arazzo = { arazzo: '1.1.0', sourceDescriptions: [{ name: 'shop', url: 'http://shop.test/asyncapi.json', type: 'asyncapi' }], workflows: [{ workflowId: 'main', steps: [{ stepId: 'wait', operationId: 'onOrder' }] }] } as any
    const neededWith = (events: Record<string, any>, secrets: Record<string, unknown>) =>
      sourcesToSignIn(sourcesToAuthorize(arazzo, arazzo.workflows[0], { shop: events }), stateOf(secrets, selecting('east')) as any)

    // Act
    const [source] = neededWith(both, { east: entered.east })
    const offered = selectionToOffer(source!, both.components.securitySchemes, stateOf({}, selecting('east')))

    // Assert
    expect(neededWith(both, {})[0]!.needed).toEqual([{ east: [] }, { west: [] }])
    expect(source!.needed).toEqual([{ west: [] }])
    expect(offered).toEqual({ selectedIndex: 1, selectedSchemes: [{ east: [] }, { west: [] }] })
    expect(neededWith(both, entered)).toEqual([])
    expect(neededWith(eventsWith({ east: secured('east'), west: { host: 'west', protocol: 'kafka' } }), {})).toEqual([])
  })
})

describe('the bridge, when the credentials change during a run', () => {
  it('is not asked for its connections again, and keeps the channel that is open', async () => {
    // Arrange
    const events = {
      asyncapi: '3.0.0',
      'x-scalar-navigation': { name: 'shop' },
      servers: { east: { host: 'y', protocol: 'kafka', security: [{ $ref: '#/components/securitySchemes/bearer' }] } },
      components: { securitySchemes: { bearer: { type: 'http', scheme: 'bearer' } } },
    }
    const channel = { kind: 'channel', identifier: 'orders', channelName: 'orders', channel: { address: 'orders' } } as any
    const signal = new AbortController().signal
    const paths: string[] = []
    vi.stubGlobal('fetch', async (url: string) => {
      paths.push(new URL(url).pathname)
      return paths.length === 1
        ? new Response('[{"name":"east","protocol":"kafka"}]')
        : new Response(`data: ${JSON.stringify({ channel: 'orders', payload: '{"id":7}', timestamp: new Date(Date.now() + 1000).toISOString() })}\n\n`)
    })
    const secrets: Record<string, unknown> = { bearer }
    const transport = brokerTransport('/bridge', scalarCredentials(stateOf(secrets)))

    // Act
    await transport.open(channel, events, signal)
    delete secrets.bearer
    const message = await transport.receive(channel, events, undefined, signal)

    // Assert
    vi.unstubAllGlobals()
    expect(message.payload).toEqual({ id: 7 })
    expect(paths).toEqual(['/bridge/connections', '/bridge/tail'])
  })
})

describe('the Authentication section', () => {
  it('starts with what Scalar holds, saves over it, and does not bring back what was cleared', () => {
    // Arrange
    const { auth } = createWorkflowAuth(() => stateOf({ bearer }))

    // Act
    const before = auth.getAuthSecrets('shop', 'bearer') as any
    auth.setAuthSecrets('shop', 'bearer', { ...bearer, 'x-scalar-secret-token': 'mine' } as any)
    const after = auth.getAuthSecrets('shop', 'bearer') as any
    auth.clearAuthSecrets('shop', 'bearer')

    // Assert
    expect(before['x-scalar-secret-token']).toBe('t0k')
    expect(after['x-scalar-secret-token']).toBe('mine')
    expect(auth.getAuthSecrets('shop', 'bearer')).toBeUndefined()
  })

  it("is Scalar's own, once per source that declares security, and feeds the runs", async () => {
    // Arrange
    const wrapper = mount(ArazzoAuthentication, {
      attachTo: document.body,
      props: {
        document: { arazzo: '1.1.0', sourceDescriptions: [{ name: 'shop', url: 'http://shop.test/openapi.json', type: 'openapi' }, { name: 'open', url: 'http://open.test/openapi.json', type: 'openapi' }], workflows: [] } as any,
        documents: { shop, open: { openapi: '3.1.0', 'x-scalar-original-source-url': 'http://open.test/openapi.json', paths: {} } },
      },
    })
    await flushPromises()

    // Act: what the section emits when a field changes.
    workflowAuth.eventBusFor(shop).emit('auth:update:security-scheme-secrets' as any, { name: 'basic', payload: { type: 'http', 'x-scalar-secret-username': 'demo', 'x-scalar-secret-password': 'demo' } } as any)
    await flushPromises()

    // Assert
    expect(wrapper.findAll('[data-source]').map((section) => section.attributes('data-source'))).toEqual(['shop'])
    expect(wrapper.text()).toContain('Authentication · shop')
    expect(scalarCredentials(workflowAuth.auth)(shop, operation()).header).toEqual({ Authorization: `Basic ${btoa('demo:demo')}` })
    wrapper.unmount()
  })
})

describe('API keys a step sets itself', () => {
  it.each([
    ['header', 'x-key'],
    ['query', 'k'],
  ])('are hidden like those that were entered (%s)', async (location, name) => {
    // Arrange
    const root = {
      openapi: '3.1.0',
      'x-scalar-original-source-url': 'http://shop.test/openapi.json',
      components: { securitySchemes: { header: { type: 'apiKey', in: 'header', name: 'X-Key' }, query: { $ref: '#/components/securitySchemes/k' }, k: { type: 'apiKey', in: 'query', name: 'k' } } },
    }
    const target = { kind: 'operation', path: '/buy', method: 'post', operation: {} } as any
    const request = vi.fn(async (_url: string, _init: RequestInit) => new Response('{}'))
    const hide = vi.fn()
    vi.stubGlobal('fetch', request)

    // Act
    const exchange = await httpTransport(undefined, undefined, hide)({ target, root, parameters: [{ name, in: location, value: 's3cret' }, { name: 'page', in: location, value: '2' }], signal: new AbortController().signal })

    // Assert
    vi.unstubAllGlobals()
    expect(exchange.auth).toEqual({ schemes: [], missing: undefined, secrets: [name] })
    expect(hide.mock.calls).toEqual([[['s3cret']]])
    expect(JSON.stringify(request.mock.calls[0])).toContain('s3cret')
  })
})
