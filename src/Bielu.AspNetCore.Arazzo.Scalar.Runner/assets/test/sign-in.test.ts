// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { scalarCredentials, sourcesToAuthorize } from '../src/credentials'
import { signInWithPopup, sourcesToSignIn } from '../src/sign-in'
import { createWorkflowAuth } from '../src/workflow-auth'

const oauth2 = {
  type: 'oauth2',
  flows: { authorizationCode: { authorizationUrl: 'https://login.test/authorize', tokenUrl: 'https://login.test/token', scopes: { read: '', write: '' }, 'x-usePkce': 'SHA-256' } },
}
const configured = { authentication: { securitySchemes: { login: { flows: { authorizationCode: { 'x-scalar-client-id': 'scalar' } } } } } }
const source = (name: string, schemes: Record<string, unknown>, security: Record<string, string[]>[]) => ({
  name,
  document: { openapi: '3.1.0', 'x-scalar-navigation': { name }, security, components: { securitySchemes: schemes } } as Record<string, any>,
})
const jwt = (exp: number) => `e30.${btoa(JSON.stringify({ exp })).replace(/=/g, '')}.sig`

const fetchMock = vi.fn()
const openMock = vi.fn()
/** The provider answers as soon as its window opens. */
const answer = (parameters: Record<string, string>) =>
  openMock.mockImplementation((url: URL) => ({
    location: { href: `http://page.test/scalar?${new URLSearchParams({ ...parameters, state: new URL(url).searchParams.get('state')! })}` },
    closed: false,
    close: vi.fn(),
  }))

beforeEach(() => {
  fetchMock.mockReset()
  openMock.mockReset()
  vi.stubGlobal('fetch', fetchMock)
  vi.stubGlobal('open', openMock)
  answer({ code: 'c0de' })
  fetchMock.mockImplementation(async (url: string) =>
    new Response(
      JSON.stringify(
        String(url).includes('openid-configuration')
          ? { authorization_endpoint: 'https://login.test/authorize', token_endpoint: 'https://login.test/token', grant_types_supported: ['authorization_code'], code_challenge_methods_supported: ['S256'], scopes_supported: ['openid'] }
          : { access_token: 't0k3n' },
      ),
    ),
  )
})
afterEach(() => vi.unstubAllGlobals())

const enter = (state: ReturnType<typeof createWorkflowAuth>, of: { document: Record<string, any> }, name: string, payload: object) =>
  state.eventBusFor(of.document).emit('auth:update:security-scheme-secrets', { name, payload } as any)

describe('sourcesToSignIn', () => {
  it('has a source until its user name and password are entered', () => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const shop = source('shop', { basic: { type: 'http', scheme: 'basic' } }, [{ basic: [] }])
    const before = sourcesToSignIn([shop], state.auth)

    // Act
    enter(state, shop, 'basic', { type: 'http', 'x-scalar-secret-username': 'demo', 'x-scalar-secret-password': 'demo' })

    // Assert
    expect(before).toMatchObject([shop])
    expect(sourcesToSignIn([shop], state.auth)).toEqual([])
  })

  it.each([
    ['expired', -60, 1],
    ['valid', 60, 0],
  ])('reads from the token itself that it is %s', (_, seconds, expected) => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const shop = source('shop', { bearer: { type: 'http', scheme: 'bearer' } }, [{ bearer: [] }])
    enter(state, shop, 'bearer', { type: 'http', 'x-scalar-secret-token': jwt(Date.now() / 1000 + seconds) })

    // Act + Assert
    expect(sourcesToSignIn([shop], state.auth)).toHaveLength(expected)
  })

  it.each([
    ['may be left out', { basic: { type: 'http', scheme: 'basic' } }, [{ basic: [] }, {}]],
    ['are for the broker itself', { sasl: { type: 'scramSha256' } }, [{ sasl: [] }]],
  ])('leaves out a source whose credentials %s', (_, schemes, security) => {
    // Act + Assert
    expect(sourcesToSignIn([source('shop', schemes, security as Record<string, string[]>[])], createWorkflowAuth(() => undefined).auth)).toEqual([])
  })

  it.each([
    ['nothing', {}],
    ['a key that was entered', { key: [] }],
  ])('leaves out a source whose expired token can be replaced by %s, and calls it that way', (_, other) => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const shop = source('shop', { bearer: { type: 'http', scheme: 'bearer' }, key: { type: 'apiKey', in: 'header', name: 'X-Key' } }, [{ bearer: [] }, other as Record<string, string[]>])
    enter(state, shop, 'bearer', { type: 'http', 'x-scalar-secret-token': jwt(Date.now() / 1000 - 60) })
    enter(state, shop, 'key', { type: 'apiKey', 'x-scalar-secret-token': 'k3y' })

    // Act
    const { header } = scalarCredentials(state.auth)(shop.document)

    // Assert
    expect(sourcesToSignIn([shop], state.auth)).toEqual([])
    expect(header).toEqual('key' in other ? { 'X-Key': 'k3y' } : {})
  })

  it.each<[string, string, string[], number]>([
    ['a hub for a token, not for the user and password that were entered', 'hub', ['basic', 'bearer'], 1],
    ['nothing for a hub that takes no token', 'hub', ['basic'], 0],
    ['nothing for a topic when only the hub asks for something', 'topic', ['bearer'], 0],
  ])('asks %s', (_, channel, names, expected) => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const events = {
      asyncapi: '3.0.0',
      'x-scalar-navigation': { name: 'events' },
      servers: { live: { host: 'x', protocol: 'signalr', security: names.map((name) => ({ $ref: `#/components/securitySchemes/${name}` })) }, kafka: { host: 'y', protocol: 'kafka' } },
      channels: { hub: { address: 'hub', servers: [{ $ref: '#/servers/live' }] }, topic: { address: 'topic', servers: [{ $ref: '#/servers/kafka' }] } },
      operations: { call: { action: 'receive', channel: { $ref: `#/channels/${channel}` } } },
      components: { securitySchemes: { basic: { type: 'http', scheme: 'basic' }, bearer: { type: 'http', scheme: 'bearer' } } },
    }
    const workflow = { workflowId: 'main', steps: [{ stepId: 'call', operationId: 'call' }] }
    const arazzo = { arazzo: '1.1.0', sourceDescriptions: [{ name: 'events', url: 'https://app.test/events.json', type: 'asyncapi' }], workflows: [workflow] } as any
    const documents = { events: { ...events, 'x-scalar-original-source-url': 'https://app.test/events.json' } }
    enter(state, { document: documents.events }, 'basic', { type: 'http', 'x-scalar-secret-username': 'u', 'x-scalar-secret-password': 'p' })

    // Act
    const sources = sourcesToSignIn(sourcesToAuthorize(arazzo, workflow, documents), state.auth)

    // Assert
    expect(sources).toHaveLength(expected)
  })

  it('goes by what the operation asks for, not the document', () => {
    // Arrange
    const shop = source('shop', { basic: { type: 'http', scheme: 'basic' } }, [{ basic: [] }])

    // Act + Assert
    expect(sourcesToSignIn([{ ...shop, calls: [{ operation: { security: [] } }] }], createWorkflowAuth(() => undefined).auth)).toEqual([])
  })
})

describe('signInWithPopup', () => {
  it('signs in once for the sources of one client, with the scopes selected', async () => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const sources = ['shop', 'hub'].map((name) => source(name, { login: oauth2 }, [{ login: ['read'] }]))

    // Act
    const result = await signInWithPopup(sources, state, configured)

    // Assert
    expect(result).toBeUndefined()
    expect(openMock).toHaveBeenCalledTimes(1)
    const url = new URL(openMock.mock.calls[0]![0])
    expect(Object.fromEntries(url.searchParams)).toMatchObject({ client_id: 'scalar', scope: 'read', code_challenge_method: 'S256' })
    expect(sourcesToSignIn(sources, state.auth, configured)).toEqual([])
  })

  it('asks for the scopes the calls need as well', async () => {
    // Arrange
    const shop = { ...source('shop', { login: oauth2 }, [{ login: ['read'] }]), calls: [{ operation: { security: [{ login: ['write', 'unknown'] }] } }] }

    // Act
    await signInWithPopup([shop], createWorkflowAuth(() => undefined), configured)

    // Assert
    expect(new URL(openMock.mock.calls[0]![0]).searchParams.get('scope')).toBe('read write')
  })

  it('asks for the scopes of every call, also of those that would do without', async () => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const shop = {
      ...source('shop', { login: oauth2, key: { type: 'apiKey', in: 'header', name: 'X-Key' } }, []),
      calls: [{ operation: { security: [{ login: ['read'] }] } }, { operation: { security: [{ login: ['write'] }, { key: [] }] } }],
    }
    enter(state, shop, 'key', { type: 'apiKey', 'x-scalar-secret-token': 'k3y' })

    // Act
    const result = await signInWithPopup(sourcesToSignIn([shop], state.auth, configured), state, configured)

    // Assert
    expect(result).toBeUndefined()
    expect(new URL(openMock.mock.calls[0]![0]).searchParams.get('scope')).toBe('read write')
  })

  it('signs in with what the call can carry, not with a cookie it cannot', async () => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const security = [{ session: [] }, { login: [] }]
    const shop = { ...source('shop', { session: { type: 'apiKey', in: 'cookie', name: 'sid' }, login: oauth2 }, security), calls: [{ operation: { security } }] }
    enter(state, shop, 'session', { type: 'apiKey', 'x-scalar-secret-token': 's3' })

    // Act
    const result = await signInWithPopup(sourcesToSignIn([shop], state.auth, configured, true), state, configured)

    // Assert
    expect(result).toBeUndefined()
    expect(openMock).toHaveBeenCalledTimes(1)
  })

  it('shares a sign-in at one provider between servers, but not one at the servers themselves', async () => {
    // Arrange
    const relative = structuredClone(oauth2)
    Object.assign(relative.flows.authorizationCode, { authorizationUrl: '/authorize', tokenUrl: '/token' })
    const at = (tenant: string, scheme: object) => {
      const { name, document } = source(tenant, { login: scheme }, [{ login: [] }])
      return { name, document: { ...document, servers: [{ url: 'https://{tenant}.test', variables: { tenant: { default: tenant } } }] } }
    }
    await signInWithPopup([at('a', oauth2), at('b', oauth2)], createWorkflowAuth(() => undefined), configured)
    const shared = openMock.mock.calls.length
    openMock.mockClear()
    fetchMock.mockClear()

    // Act
    await signInWithPopup([at('a', relative), at('b', relative)], createWorkflowAuth(() => undefined), configured)

    // Assert
    expect(shared).toBe(1)
    expect(openMock.mock.calls.map(([url]) => new URL(url).origin + new URL(url).pathname)).toEqual(['https://a.test/authorize', 'https://b.test/authorize'])
    expect(fetchMock.mock.calls.map(([url]) => String(url))).toEqual(['https://a.test/token', 'https://b.test/token'])
  })

  it.each([
    ['/api', 'http://localhost:3000/api/token'],
    ['https://shop.test/api', 'https://shop.test/token'],
  ])('resolves a relative URL against the server %s as Scalar does', async (url, expected) => {
    // Arrange
    const relative = structuredClone(oauth2)
    relative.flows.authorizationCode.tokenUrl = 'token'
    const { name, document } = source('shop', { login: relative }, [{ login: [] }])
    const { authorizeOauth2 } = await import('scalar-oauth/oauth')
    const flow = { ...relative.flows.authorizationCode, 'x-scalar-secret-client-id': 'scalar', 'x-scalar-secret-client-secret': '', 'x-scalar-secret-redirect-uri': 'http://page.test/' }
    await authorizeOauth2({ authorizationCode: flow }, 'authorizationCode', [], { url }, '')

    // Act
    await signInWithPopup([{ name, document: { ...document, servers: [{ url }] } }], createWorkflowAuth(() => undefined), configured)

    // Assert
    expect(fetchMock.mock.calls.map(([called]) => String(called))).toEqual([expected, expected])
  })

  it('saves nothing and opens no other window once it was given up', async () => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const other = structuredClone(oauth2)
    other.flows.authorizationCode.tokenUrl = 'https://other.test/token'
    const sources = [source('shop', { login: oauth2 }, [{ login: [] }]), source('other', { login: other }, [{ login: [] }])]
    let current = true
    fetchMock.mockImplementation(async () => {
      current = false
      return new Response(JSON.stringify({ access_token: 'late' }))
    })

    // Act
    const result = await signInWithPopup(sources, state, configured, () => current)

    // Assert
    expect(result).toBeUndefined()
    expect(openMock).toHaveBeenCalledTimes(1)
    expect(sourcesToSignIn(sources, state.auth, configured)).toMatchObject(sources)
  })

  it('keeps the configured client ID for the hub of an AsyncAPI document', async () => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const { scopes, ...flow } = oauth2.flows.authorizationCode
    const hub = {
      name: 'hub',
      document: {
        asyncapi: '3.0.0',
        'x-scalar-navigation': { name: 'hub' },
        servers: { signalr: { host: 'app.test', protocol: 'signalr', security: [{ $ref: '#/components/securitySchemes/login' }] } },
        components: { securitySchemes: { login: { type: 'oauth2', flows: { authorizationCode: { ...flow, availableScopes: scopes } } } } },
      } as Record<string, any>,
    }
    const before = sourcesToSignIn([hub], state.auth, configured)

    // Act
    const result = await signInWithPopup([hub], state, configured)

    // Assert
    expect(before).toMatchObject([hub])
    expect(result).toBeUndefined()
    expect(new URL(openMock.mock.calls[0]![0]).searchParams.get('client_id')).toBe('scalar')
    expect(sourcesToSignIn([hub], state.auth, configured)).toEqual([])
  })

  it.each([
    ['private', 1],
    ['public', 0],
  ])('goes by the server of the hub that is called, not the others of the document: %s', async (channel, expected) => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const { scopes, ...flow } = oauth2.flows.authorizationCode
    const hub = {
      asyncapi: '3.0.0',
      'x-scalar-navigation': { name: 'hub' },
      'x-scalar-original-source-url': 'https://app.test/asyncapi.json',
      servers: { inside: { host: 'in.test', protocol: 'signalr', security: [{ $ref: '#/components/securitySchemes/login' }] }, outside: { host: 'out.test', protocol: 'signalr' } },
      channels: { private: { address: 'private', servers: [{ $ref: '#/servers/inside' }] }, public: { address: 'public', servers: [{ $ref: '#/servers/outside' }] } },
      operations: { call: { action: 'receive', channel: { $ref: `#/channels/${channel}` } } },
      components: { securitySchemes: { login: { type: 'oauth2', flows: { authorizationCode: { ...flow, availableScopes: scopes } } } } },
    }
    const workflow = { workflowId: 'main', steps: [{ stepId: 'call', operationId: 'call' }] }
    const arazzo = { arazzo: '1.1.0', sourceDescriptions: [{ name: 'hub', url: 'https://app.test/asyncapi.json', type: 'asyncapi' }], workflows: [workflow] } as any
    const sources = sourcesToSignIn(sourcesToAuthorize(arazzo, workflow, { hub }), state.auth, configured)

    // Act
    const result = await signInWithPopup(sources, state, configured)

    // Assert
    expect(sources).toHaveLength(expected)
    expect(result).toBeUndefined()
    expect(openMock).toHaveBeenCalledTimes(expected)
    expect(sourcesToSignIn(sources, state.auth, configured)).toEqual([])
  })

  it('does not pass a token on to a source with another provider', async () => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const other = structuredClone(oauth2)
    other.flows.authorizationCode.tokenUrl = 'https://other.test/token'

    // Act
    await signInWithPopup([source('shop', { login: oauth2 }, [{ login: [] }]), source('other', { login: other }, [{ login: [] }])], state, configured)

    // Assert
    expect(openMock).toHaveBeenCalledTimes(2)
  })

  it('looks up the provider of an OpenID Connect scheme, and asks for the client ID when there is none', async () => {
    // Arrange
    const state = createWorkflowAuth(() => undefined)
    const shop = source('shop', { sso: { type: 'openIdConnect', openIdConnectUrl: 'https://login.test/.well-known/openid-configuration' } }, [{ sso: [] }])
    const before = await signInWithPopup([shop], state)
    enter(state, shop, 'sso', { type: 'openIdConnect', authorizationCode: { 'x-scalar-secret-client-id': 'typed' } })

    // Act
    const result = await signInWithPopup([shop], state)

    // Assert
    expect(before).toBe('shop: enter the client ID to sign in with')
    expect(result).toBeUndefined()
    expect(new URL(openMock.mock.calls[0]![0]).searchParams.get('client_id')).toBe('typed')
    expect(sourcesToSignIn([shop], state.auth)).toEqual([])
  })

  it('says why when the provider refuses, or the window is blocked', async () => {
    // Arrange
    const shop = source('shop', { login: oauth2 }, [{ login: [] }])
    answer({ error: 'access_denied' })
    const refused = await signInWithPopup([shop], createWorkflowAuth(() => undefined), configured)
    openMock.mockReturnValue(null)

    // Act
    const blocked = await signInWithPopup([shop], createWorkflowAuth(() => undefined), configured)

    // Assert
    expect(refused).toBe('shop: OAuth error: access_denied')
    expect(blocked).toBe('shop: Failed to open auth window')
  })

  it('leaves a user name and password to the reader', async () => {
    // Act
    const result = await signInWithPopup([source('shop', { basic: { type: 'http', scheme: 'basic' } }, [{ basic: [] }])], createWorkflowAuth(() => undefined))

    // Assert
    expect(result).toBe('')
    expect(openMock).not.toHaveBeenCalled()
  })
})
