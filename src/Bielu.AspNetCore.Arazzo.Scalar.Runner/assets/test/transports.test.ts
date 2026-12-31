// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ChannelTarget, OperationTarget } from '@bielu/scalar-arazzo/helpers/resolve-target'
import { answers, brokerChannel, brokerTransport, DEFAULT_BROKER_PATH, fetchTransport, type HttpCall, httpTransport, missingParameters, serverOf, withParameters } from '../src/transports'

type AnyRecord = Record<string, any>

/** The parts of a `Response` the transports read, so the tests do not depend on the DOM's implementation of it. */
const reply = (body: string, { status = 200, type = 'application/json', headers = {} as Record<string, string> } = {}) =>
  ({
    ok: status >= 200 && status < 300,
    status,
    headers: new Headers({ 'content-type': type, ...headers }),
    text: async () => body,
    json: async () => JSON.parse(body),
  }) as unknown as Response

const fetchMock = vi.fn<(url: string, init: RequestInit) => Promise<Response>>()

beforeEach(() => {
  fetchMock.mockReset()
  vi.stubGlobal('fetch', fetchMock)
  ;(window as AnyRecord).happyDOM.setURL('https://page.test/docs/index.html')
})

afterEach(() => vi.unstubAllGlobals())

describe('serverOf', () => {
  it('uses the selected server, else the first', () => {
    // Arrange
    const servers = [{ url: 'https://one.test' }, { url: 'https://two.test/v2' }]

    // Act
    const results = [serverOf({ servers }), serverOf({ servers, 'x-scalar-selected-server': 'https://two.test/v2' }), serverOf({ servers, 'x-scalar-selected-server': 'https://gone.test' })]

    // Assert
    expect(results).toEqual(['https://one.test/', 'https://two.test/v2', 'https://one.test/'])
  })

  it('fills in the default of each server variable', () => {
    // Act
    const result = serverOf({ servers: [{ url: 'https://{region}.test/{version}', variables: { region: { default: 'eu' }, version: { default: 'v1' } } }] })

    // Assert
    expect(result).toBe('https://eu.test/v1')
  })

  it('resolves a relative server against where the document was loaded from', () => {
    // Arrange
    const source = 'https://api.test/specs/openapi.json'

    // Act
    const results = [
      serverOf({ servers: [{ url: './v1' }], 'x-scalar-original-source-url': source }),
      serverOf({ servers: [{ url: '/v1' }], 'x-scalar-original-source-url': source }),
      serverOf({ 'x-scalar-original-source-url': source }),
      serverOf({ servers: [{ url: '/v1' }], 'x-scalar-original-source-url': '/openapi/v1.json' }),
      serverOf({ servers: [{ url: '/v1' }] }),
      serverOf({}),
    ]

    // Assert
    expect(results).toEqual(['https://api.test/specs/v1', 'https://api.test/v1', 'https://api.test/', 'https://page.test/v1', 'https://page.test/v1', 'https://page.test/'])
  })
})

describe('fetchTransport', () => {
  const operation = (path: string, method = 'get', details: AnyRecord = {}): OperationTarget => ({
    kind: 'operation',
    identifier: 'op',
    sourceName: 'api',
    documentName: 'api',
    method,
    path,
    operation: details,
  })

  const call = (overrides: Partial<HttpCall> = {}) =>
    fetchTransport({
      target: operation('/orders'),
      root: { openapi: '3.1.0', servers: [{ url: 'https://api.test/v1/' }] },
      parameters: [],
      signal: new AbortController().signal,
      ...overrides,
    })

  const sent = () => {
    const [url, init] = fetchMock.mock.calls.at(-1)!
    return { url, init, headers: init.headers as Record<string, string> }
  }

  it('puts path, query and header parameters where they belong, encoded', async () => {
    // Arrange
    fetchMock.mockResolvedValue(reply('{}'))

    // Act
    const exchange = await call({
      target: operation('/orders/{id}/lines/{line}'),
      parameters: [
        { name: 'id', in: 'path', value: 'a/b c' },
        { name: 'line', in: 'path', value: 0 },
        { name: 'q', in: 'query', value: 'x&y=ż' },
        { name: 'tag', in: 'query', value: ['one', 'two'] },
        { name: 'X-Trace', in: 'header', value: 12 },
        { name: 'absent', in: 'query', value: undefined },
      ],
    })

    // Assert
    expect(sent().url).toBe('https://api.test/v1/orders/a%2Fb%20c/lines/0?q=x%26y%3D%C5%BC&tag=one&tag=two')
    expect(sent().init.method).toBe('GET')
    expect(sent().headers).toEqual({ 'X-Trace': '12' })
    expect(sent().init.body).toBeUndefined()
    expect(exchange.request).toEqual({
      header: { 'X-Trace': '12' },
      path: { id: 'a/b c', line: 0 },
      query: { q: 'x&y=ż', tag: ['one', 'two'] },
      body: undefined,
    })
  })

  it('takes the location of a parameter without one from the operation', async () => {
    // Arrange
    fetchMock.mockResolvedValue(reply('{}'))
    const target = operation('/orders/{id}', 'get', { parameters: [{ name: 'id', in: 'path' }, { $ref: '#/components/parameters/Trace' }] })
    const root = { servers: [{ url: 'https://api.test' }], components: { parameters: { Trace: { name: 'trace', in: 'header' } } } }

    // Act
    await call({ target, root, parameters: [{ name: 'id', value: 5 }, { name: 'trace', value: 't' }, { name: 'page', value: 2 }] })

    // Assert
    expect(sent().url).toBe('https://api.test/orders/5?page=2')
    expect(sent().headers).toEqual({ trace: 't' })
  })

  it('writes a list in the path or a header as OpenAPI does by default, with commas', async () => {
    // Arrange
    fetchMock.mockResolvedValue(reply('{}'))

    // Act
    await call({ target: operation('/orders/{ids}'), parameters: [{ name: 'ids', in: 'path', value: [1, 'a,b'] }, { name: 'X-Tags', in: 'header', value: ['x', 'y'] }] })

    // Assert
    expect(sent().url).toBe('https://api.test/v1/orders/1,a%2Cb')
    expect(sent().headers).toEqual({ 'X-Tags': 'x,y' })
  })

  it.each([undefined, null, ''])('refuses a path parameter whose value is %j', async (value) => {
    // Act
    const act = call({ target: operation('/orders/{id}'), parameters: [{ name: 'id', in: 'path', value }] })

    // Assert
    await expect(act).rejects.toThrow('“id” has no value')
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('refuses a cookie without a proxy, which a page cannot set, and a target that is not under paths', async () => {
    // Act
    const results = await Promise.allSettled([call({ parameters: [{ name: 'session', in: 'cookie', value: 's' }] }), call({ target: { ...operation('/x'), path: undefined, webhook: 'x' } })])

    // Assert
    expect(results.map((result) => result.status)).toEqual(['rejected', 'rejected'])
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('calls the server of the operation, or of its path, over the one of the document', async () => {
    // Arrange
    fetchMock.mockResolvedValue(reply('{}'))
    const root = { servers: [{ url: 'https://api.test' }], paths: { '/orders': { servers: [{ url: 'https://path.test' }] } } }

    // Act
    await call({ root })
    const ofPath = sent().url
    await call({ root, target: operation('/orders', 'get', { servers: [{ url: 'https://operation.test/v3' }] }) })
    const ofOperation = sent().url

    // Assert
    expect([ofPath, ofOperation]).toEqual(['https://path.test/orders', 'https://operation.test/v3/orders'])
  })

  it('sends a JSON body, and reads a JSON answer', async () => {
    // Arrange
    fetchMock.mockResolvedValue(reply('{"id":7}', { status: 201, type: 'application/problem+json; charset=utf-8', headers: { 'x-request-id': 'r1' } }))

    // Act
    const exchange = await call({ target: operation('/orders', 'post'), body: { sku: 'A' } })

    // Assert
    expect(sent().init).toMatchObject({ method: 'POST', body: '{"sku":"A"}', headers: { 'Content-Type': 'application/json' } })
    expect(exchange).toEqual({
      url: 'https://api.test/v1/orders',
      method: 'POST',
      statusCode: 201,
      request: { header: { 'Content-Type': 'application/json' }, path: {}, query: {}, body: { sku: 'A' } },
      response: { header: { 'content-type': 'application/problem+json; charset=utf-8', 'x-request-id': 'r1' }, body: { id: 7 } },
    })
  })

  it('sends falsy JSON values and strings as JSON', async () => {
    // Arrange
    fetchMock.mockResolvedValue(reply(''))
    const bodies: unknown[] = []

    // Act
    for (const body of [false, 0, null, 'text']) {
      await call({ target: operation('/orders', 'put'), body })
      bodies.push(sent().init.body)
    }

    // Assert
    expect(bodies).toEqual(['false', '0', 'null', '"text"'])
  })

  it('sends a form body, without the fields that have no value', async () => {
    // Arrange
    fetchMock.mockResolvedValue(reply('{}'))

    // Act
    await call({
      target: operation('/token', 'post'),
      contentType: 'application/x-www-form-urlencoded',
      body: { grant_type: 'password', user: 'a&b', scope: ['read', 'write'], extra: { a: 1 }, absent: undefined },
    })

    // Assert
    expect(String(sent().init.body)).toBe('grant_type=password&user=a%26b&scope=read&scope=write&extra=%7B%22a%22%3A1%7D')
    expect(sent().headers).toEqual({ 'Content-Type': 'application/x-www-form-urlencoded' })
  })

  it('leaves the content type of a multipart body to the browser, which knows its boundary', async () => {
    // Arrange
    fetchMock.mockResolvedValue(reply('{}'))

    // Act
    await call({
      target: operation('/upload', 'post'),
      contentType: 'multipart/form-data',
      parameters: [{ name: 'content-type', in: 'header', value: 'multipart/form-data' }],
      body: { name: 'x', absent: undefined },
    })

    // Assert
    expect([...(sent().init.body as FormData).entries()]).toEqual([['name', 'x']])
    expect(sent().headers).toEqual({})
  })

  it('sends a text body as it is', async () => {
    // Arrange
    fetchMock.mockResolvedValue(reply('{}'))

    // Act
    await call({ target: operation('/orders', 'post'), contentType: 'application/xml', body: '<a/>' })

    // Assert
    expect(sent().init.body).toBe('<a/>')
  })

  it('takes the content type the step does not give from a header parameter, or from the operation', async () => {
    // Arrange
    fetchMock.mockResolvedValue(reply('{}'))
    const target = operation('/token', 'post', { requestBody: { content: { 'application/x-www-form-urlencoded': {} } } })

    // Act
    await call({ target, body: { a: '1' } })
    const declared = sent()
    await call({ target: operation('/x', 'post'), body: 'plain', parameters: [{ name: 'content-type', in: 'header', value: 'text/plain' }] })
    const given = sent()

    // Assert: never two of them, which fetch would join into one invalid value.
    expect(declared.headers).toEqual({ 'Content-Type': 'application/x-www-form-urlencoded' })
    expect(String(declared.init.body)).toBe('a=1')
    expect(given.headers).toEqual({ 'Content-Type': 'text/plain' })
    expect(given.init.body).toBe('plain')
  })

  it.each([
    ['text', 'hello', 'text/plain', 'hello'],
    ['JSON that is not', '<oops>', 'application/json', '<oops>'],
    ['nothing', '', 'application/json', ''],
    ['JSON called text', '{"a":1}', 'text/plain', '{"a":1}'],
  ])('keeps an answer that is %s as text', async (_, body, type, expected) => {
    // Arrange
    fetchMock.mockResolvedValue(reply(body, { type }))

    // Act
    const exchange = await call()

    // Assert
    expect(exchange.response?.body).toBe(expected)
  })

  it('says what a network failure may be', async () => {
    // Arrange
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))

    // Act
    const act = call()

    // Assert
    await expect(act).rejects.toThrow('No response from https://api.test/v1/orders: the server is not reachable, or does not allow calls from this page (CORS)')
  })

  it('keeps credentials in the query out of that message', async () => {
    // Arrange
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))
    const transport = httpTransport(() => ({ header: {}, query: { apiKey: 'secret' }, schemes: ['key'] }))

    // Act
    const error = await transport({ target: { kind: 'operation', identifier: 'get', path: '/orders', method: 'get', operation: {} } as unknown as OperationTarget, root: { servers: [{ url: 'https://api.test' }] }, parameters: [{ name: 'token', in: 'query', value: 'own' }], signal: new AbortController().signal }).catch((reason: Error) => reason.message)

    // Assert
    expect(error).toContain('No response from https://api.test/orders: ')
    expect(error).not.toMatch(/secret|own/)
  })

  it('keeps the values of path parameters, and the login of a server, out of that message', async () => {
    // Arrange
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))
    const target = { kind: 'operation', identifier: 'reset', path: '/reset/{code}', method: 'post', operation: {} } as unknown as OperationTarget

    // Act
    const act = fetchTransport({ target, root: { servers: [{ url: 'https://ada:pw@api.test/v1/' }] }, parameters: [{ name: 'code', in: 'path', value: 's&cret' }], signal: new AbortController().signal })

    // Assert
    await expect(act).rejects.toThrow('No response from https://api.test/v1/reset/{code}: ')
    expect(fetchMock.mock.calls[0]![0]).toBe('https://ada:pw@api.test/v1/reset/s%26cret')
  })

  describe('with a proxy', () => {
    const through = (proxyUrl: string, url = 'https://api.test/v1', parameters: HttpCall['parameters'] = []) =>
      httpTransport(undefined, proxyUrl)({ target: operation('/orders'), root: { servers: [{ url }] }, parameters, signal: new AbortController().signal })

    it.each([
      ['another origin', 'https://proxy.example.com', 'https://api.shop.com/v1', 'https://proxy.example.com/?scalar_url=https%3A%2F%2Fapi.shop.com%2Fv1%2Forders'],
      ['any server when the proxy is on this page', '/proxy', 'http://localhost:5000', '/proxy?scalar_url=http%3A%2F%2Flocalhost%3A5000%2Forders'],
      ['not a local server, which a remote proxy cannot reach', 'https://proxy.example.com', 'http://localhost:5000', 'http://localhost:5000/orders'],
      ['not a server on the proxy’s own origin', 'https://api.shop.com/proxy', 'https://api.shop.com', 'https://api.shop.com/orders'],
      ['nothing when it is empty', '', 'https://api.shop.com', 'https://api.shop.com/orders'],
    ])('calls %s through it, and shows the URL of the API', async (_, proxyUrl, url, expected) => {
      // Arrange
      fetchMock.mockResolvedValue(reply('{}'))

      // Act
      const exchange = await through(proxyUrl, url)

      // Assert
      expect(sent().url).toBe(expected)
      expect(exchange.url).toBe(`${url}/orders`)
    })

    it('hands it the headers a page cannot set, and shows those the API sent', async () => {
      // Arrange
      fetchMock.mockResolvedValue(reply('{}', { headers: { 'x-scalar-modified-headers': 'content-security-policy', 'content-security-policy': 'sandbox', 'x-scalar-original-content-security-policy': "default-src 'self'" } }))

      // Act
      const exchange = await through('/proxy', undefined, [{ name: 'User-Agent', in: 'header', value: 'runner' }, { name: 'X-Trace', in: 'header', value: '1' }])

      // Assert
      expect(sent().headers).toEqual({ 'x-scalar-user-agent': 'runner', 'X-Trace': '1' })
      expect(exchange.request!.header).toEqual({ 'User-Agent': 'runner', 'X-Trace': '1' })
      expect(exchange.response!.header).toEqual({ 'content-type': 'application/json', 'content-security-policy': "default-src 'self'" })
    })

    it('hands it the cookies, also those of a header the step sets', async () => {
      // Arrange
      fetchMock.mockResolvedValue(reply('{}'))
      const cookies: HttpCall['parameters'] = [{ name: 'session', in: 'cookie', value: 's=1' }, { name: 'ids', in: 'cookie', value: [1, 2] }]

      // Act
      const exchange = await through('/proxy', undefined, cookies)
      const alone = sent().headers
      await through('/proxy', undefined, [{ name: 'cookie', in: 'header', value: 'theme=dark' }, ...cookies])

      // Assert
      expect(alone).toEqual({ 'x-scalar-cookie': 'session=s=1; ids=1,2' })
      expect(exchange.request!.header).toEqual({ Cookie: 'session=s=1; ids=1,2' })
      expect(sent().headers).toEqual({ 'x-scalar-cookie': 'theme=dark; session=s=1; ids=1,2' })
    })

    const withCookie = (cookie: Record<string, string>, parameters: HttpCall['parameters'], hide?: (secrets: string[]) => void) =>
      httpTransport(() => ({ schemes: ['key'], header: {}, query: {}, cookie }) as never, '/proxy', hide)({ target: operation('/orders'), root: { servers: [{ url: 'https://api.test/v1' }] }, parameters, signal: new AbortController().signal })

    it('prefers a cookie in the header the step sets over the credential of that name', async () => {
      // Arrange
      fetchMock.mockResolvedValue(reply('{}'))

      // Act
      const exchange = await withCookie({ session: 'configured', key: 'k3y' }, [{ name: 'cookie', in: 'header', value: 'theme=dark; session=own' }])

      // Assert
      expect(sent().headers).toEqual({ 'x-scalar-cookie': 'theme=dark; session=own; key=k3y' })
      expect(exchange.auth!.secrets).toEqual(['Cookie'])
    })

    it('sends cookies named like what every object has', async () => {
      // Arrange
      fetchMock.mockResolvedValue(reply('{}'))

      // Act
      await withCookie({ constructor: 'c' } as never, [{ name: '__proto__', in: 'cookie', value: 'p' }])

      // Assert
      expect(sent().headers).toEqual({ 'x-scalar-cookie': '__proto__=p; constructor=c' })
    })

    it.each([
      ['theme', 'a; admin=1'],
      ['theme', '漢'],
      ['theme', 'a\r\nb'],
      ['a=b', 'c'],
      ['', 'c'],
    ])('refuses a cookie that would not arrive as it is: %s=%s', async (name, value) => {
      // Act + Assert
      await expect(through('/proxy', undefined, [{ name, in: 'cookie', value }])).rejects.toThrow(`The cookie “${name}” cannot be sent`)
      expect(fetchMock).not.toHaveBeenCalled()
    })

    it('names the cookies to hide before it makes the call', async () => {
      // Arrange
      const hide = vi.fn()
      fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))

      // Act
      await withCookie({ key: 'k' }, [{ name: 'Cookie', in: 'header', value: 'session=abc=123; theme=on' }, { name: 'id', in: 'cookie', value: 'user-7' }], hide).catch(() => undefined)

      // Assert
      expect(hide.mock.calls).toEqual([[['abc=123', 'on', 'user-7', 'k']]])
    })

    it.each([
      ['network failure\n', 503, { 'x-content-type-options': 'nosniff' }],
      ['Forbidden: Access to private addresses is not allowed. Please use a public domain name.\n', 403, {}],
      ['Proxy error: Request', 500, {}],
    ])('does not take its own failure for the answer of the API: %s', async (body, status, headers) => {
      // Arrange
      fetchMock.mockResolvedValue(reply(body, { status, type: 'text/plain; charset=utf-8', headers }))

      // Act + Assert
      await expect(through('/proxy')).rejects.toThrow(`Scalar's proxy got no response for https://api.test/v1/orders: ${body.trim()} (${status})`)
    })

    it.each([
      ['another text', '/proxy', 'Out of stock', 'text/plain', {}],
      ['the same text passed on from the API', '/proxy', 'request failed', 'text/plain', { 'x-forwarded-host': 'https://api.test/v1/orders' }],
      ['the same text as JSON', '/proxy', '"request failed"', 'application/json', {}],
      ['the same text without a proxy', '', 'request failed', 'text/plain', {}],
    ])('takes an error for the answer of the API: %s', async (_, proxyUrl, body, type, headers) => {
      // Arrange
      fetchMock.mockResolvedValue(reply(body, { status: 503, type, headers: headers as Record<string, string> }))

      // Act
      const exchange = await through(proxyUrl)

      // Assert
      expect(exchange.statusCode).toBe(503)
    })

    it('says that it is the proxy that did not answer', async () => {
      // Arrange
      fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))

      // Act + Assert
      await expect(through('/proxy')).rejects.toThrow("No response for https://api.test/v1/orders from Scalar's proxy: it is not reachable, or does not allow calls from this page (CORS)")
    })
  })

  it('passes on why it was stopped', async () => {
    // Arrange
    const controller = new AbortController()
    fetchMock.mockImplementation(async (_, init) => {
      controller.abort(new Error('No answer within 1 s'))
      throw init.signal!.reason
    })

    // Act
    const act = call({ signal: controller.signal })

    // Assert
    await expect(act).rejects.toThrow('No answer within 1 s')
  })
})

describe('brokerChannel', () => {
  const channel = (details: AnyRecord): ChannelTarget => ({
    kind: 'channel',
    identifier: 'c',
    sourceName: 'events',
    documentName: 'events',
    channelName: 'orderPlaced',
    channel: details,
    operation: undefined,
  })

  it.each([
    ['the Kafka topic', { address: 'a', bindings: { kafka: { topic: 'orders' } } }, { protocol: 'kafka', address: 'orders' }],
    ['the address of a binding without a topic', { address: 'a', bindings: { kafka: {} } }, { protocol: 'kafka', address: 'a' }],
    ['the AMQP queue', { address: 'a', bindings: { amqp: { queue: { name: 'q' }, exchange: { name: 'x' } } } }, { protocol: 'amqp', address: 'q' }],
    ['the AMQP exchange', { address: 'a', bindings: { amqp: { exchange: { name: 'x' } } } }, { protocol: 'amqp', address: 'x' }],
    ['the MQTT address', { address: 'a/b', bindings: { mqtt: {} } }, { protocol: 'mqtt', address: 'a/b' }],
    ['the name of a channel without an address', { bindings: { kafka: {} } }, { protocol: 'kafka', address: 'orderPlaced' }],
  ])('names a channel by %s', (_, details, expected) => {
    // Act
    const result = brokerChannel(channel(details), {})

    // Assert
    expect(result).toEqual(expected)
  })

  it('takes the protocol from the servers the channel is on', () => {
    // Arrange
    const root = { servers: { web: { protocol: 'ws' }, kafka: { protocol: 'kafka' }, mosquitto: { protocol: 'mqtt' } } }
    const on = (...names: string[]) => channel({ address: 'a', servers: names.map((name) => ({ $ref: `#/servers/${name}` })) })

    // Act
    const results = [channel({ address: 'a' }), on('mosquitto'), on('web')].map((target) => brokerChannel(target, root)?.protocol)

    // Assert: without servers of its own a channel is on all of the document's.
    expect(results).toEqual(['kafka', 'mqtt', undefined])
  })
})

describe('withParameters', () => {
  const root = { components: { parameters: { Region: { default: 'eu' } } } }
  const target = (details: AnyRecord = {}): ChannelTarget => ({
    kind: 'channel',
    identifier: 'c',
    sourceName: 'events',
    documentName: 'events',
    channelName: 'orders',
    channel: { address: 'orders.{region}.{id}', parameters: { id: { location: '$message.payload#/id' }, region: { $ref: '#/components/parameters/Region' } }, bindings: { kafka: {} }, ...details },
    operation: undefined,
  })
  const addressOf = (channel: ChannelTarget) => brokerChannel(channel, root)?.address

  it.each<[string, HttpCall['parameters'], string]>([
    ['what the step gives, as it is', [{ name: 'id', in: 'path', value: 'a/b 1' }, { name: 'region', value: 'us' }], 'orders.us.a/b 1'],
    ['where the message has it, and its default', [], 'orders.eu.located $message.payload#/id'],
    ['not a header, or an empty value', [{ name: 'region', in: 'header', value: 'us' }, { name: 'id', in: 'path', value: '' }], 'orders.eu.located $message.payload#/id'],
    ['zero', [{ name: 'id', in: 'path', value: 0 }], 'orders.eu.0'],
  ])('fills in %s', (_, given, expected) => {
    // Act + Assert
    expect(addressOf(withParameters(target(), root, given, (expression) => `located ${expression}`))).toBe(expected)
  })

  it.each([
    ['topic', { kafka: { topic: 'o-{id}' } }],
    ['queue', { amqp: { queue: { name: 'o-{id}' } } }],
    ['exchange', { amqp: { exchange: { name: 'o-{id}' } } }],
  ])('fills in the %s of the binding, and leaves the document as it is', (_, bindings) => {
    // Arrange
    const channel = target({ bindings })
    const before = JSON.stringify(channel)

    // Act
    const result = withParameters(channel, root, [{ name: 'id', value: 7 }])

    // Assert
    expect(addressOf(result)).toBe('o-7')
    expect(JSON.stringify(channel)).toBe(before)
  })

  it('says which have no value, and none is called', async () => {
    // Arrange
    const channel = withParameters(target(), root, [])

    // Act
    const act = brokerTransport().send(channel, root, { header: {}, payload: 1 }, new AbortController().signal)

    // Assert
    expect(missingParameters(channel, root)).toEqual(['id'])
    await expect(act).rejects.toThrow('The address of channel “orders” has no value for id')
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('leaves a channel alone whose address only looks like it has parameters', () => {
    // Arrange
    const channel = target({ address: '{x}', parameters: undefined })

    // Act + Assert
    expect(withParameters(channel, root, [{ name: 'x', value: 1 }])).toBe(channel)
    expect(missingParameters(channel, root)).toEqual([])
  })
})

describe('answers', () => {
  it('matches on the key, a header or a value anywhere in the payload', () => {
    // Arrange
    const message = { key: 'k1', header: { correlationId: 'h1' }, payload: { order: { id: 42 }, lines: [{ sku: 'A' }] } }

    // Act
    const results = ['k1', 'h1', 42, '42', 'A', 'other', 'correlationId', '4'].map((wanted) => answers(message, wanted))

    // Assert
    expect(results).toEqual([true, true, true, true, true, false, false, false])
  })
})

describe('brokerTransport', () => {
  const NOW = Date.parse('2026-01-01T12:00:00Z')
  const base = `https://page.test${DEFAULT_BROKER_PATH}`
  const root = { asyncapi: '3.0.0', servers: { main: { protocol: 'kafka' } } }
  const target: ChannelTarget = {
    kind: 'channel',
    identifier: 'onOrderPlaced',
    sourceName: 'events',
    documentName: 'events',
    channelName: 'orderPlaced',
    channel: { address: 'orders', bindings: { kafka: {} } },
    operation: { action: 'receive' },
  }

  /** The bridge of ScalarBrokerEndpointRouteBuilderExtensions: its connections, a stream per tail, and what is published. */
  const bridge = ({ connections = [{ name: 'main', protocol: 'kafka', endpoint: 'localhost:9092' }] as AnyRecord[], tail = undefined as Response | undefined, dated = true } = {}) => {
    const encoder = new TextEncoder()
    const streams: ReadableStreamDefaultController<Uint8Array>[] = []
    const published: AnyRecord[] = []
    fetchMock.mockImplementation(async (url, init) => {
      if (url.endsWith('/connections')) {
        return reply(JSON.stringify(connections), { headers: dated ? { date: new Date(NOW).toUTCString() } : {} })
      }
      if (url.includes('/tail?')) {
        const body = new ReadableStream<Uint8Array>({
          start: (controller) => {
            streams.push(controller)
            init.signal!.addEventListener('abort', () => controller.error(init.signal!.reason))
          },
        })
        return tail ?? ({ ok: true, status: 200, headers: new Headers(), body } as unknown as Response)
      }
      published.push(JSON.parse(init.body as string))
      return reply('{"channel":"orders","timestamp":"2026-01-01T12:00:00Z"}')
    })
    const write = (bytes: Uint8Array | string, stream = 0) => streams[stream]!.enqueue(typeof bytes === 'string' ? encoder.encode(bytes) : bytes)
    const frame = (payload: unknown, details: AnyRecord = {}) =>
      `data: ${JSON.stringify({ channel: 'orders', key: null, headers: {}, payload: JSON.stringify(payload), timestamp: new Date(NOW + 10).toISOString(), partition: 0, offset: 1, ...details })}\n\n`
    return { streams, published, write, frame, encoder }
  }

  const signal = () => new AbortController().signal

  /** Lets what was written to a stream be read. */
  const settle = () => new Promise((resolve) => setTimeout(resolve, 5))

  it('listens before it is received from, once per channel', async () => {
    // Arrange
    bridge()
    const transport = brokerTransport()

    // Act
    await Promise.all([transport.open(target, root, signal()), transport.open(target, root, signal())])

    // Assert
    expect(fetchMock.mock.calls.map(([url]) => url)).toEqual([`${base}/connections`, `${base}/tail?connection=main&channel=orders`])
  })

  it('listens again for a document with other credentials, whose messages stay its own', async () => {
    // Arrange: the bridge may let one read the channel and not the other.
    const { write, frame } = bridge()
    const [other, same] = [{ ...root }, { ...root }]
    const transport = brokerTransport(undefined, (document) => ({ header: { Authorization: document === other ? 'Bearer b' : 'Bearer a' }, query: {}, schemes: [] }))

    // Act
    for (const document of [root, other, same]) {
      await transport.open(target, document, signal())
    }
    write(frame({ id: 'for a' }))
    await settle()
    const tails = fetchMock.mock.calls.filter(([url]) => url.includes('/tail?')).map(([, init]) => (init.headers as Record<string, string>).Authorization)

    // Assert
    expect(tails).toEqual(['Bearer a', 'Bearer b'])
    await expect(transport.receive(target, other, undefined, AbortSignal.timeout(50))).rejects.toThrow()
    expect((await transport.receive(target, same, undefined, signal())).payload).toEqual({ id: 'for a' })
  })

  it('does not report a channel as open before it is, to a second step on it either', async () => {
    // Arrange
    bridge({ tail: reply('{"detail":"Not allowed to reach channel orders"}', { status: 403 }) })
    const transport = brokerTransport()

    // Act
    const results = await Promise.allSettled([transport.open(target, root, signal()), transport.open(target, root, signal())])

    // Assert
    expect(results.map((result) => (result.status === 'rejected' ? (result.reason as Error).message : 'open'))).toEqual(
      Array(2).fill('Cannot listen on orders: Not allowed to reach channel orders'),
    )
  })

  it('delivers a message that arrived before it was asked for', async () => {
    // Arrange
    const { write, frame } = bridge()
    const transport = brokerTransport()
    await transport.open(target, root, signal())
    write(frame({ id: 1 }, { key: 'k', headers: { source: 'shop' } }))
    await settle()

    // Act
    const message = await transport.receive(target, root, undefined, signal())

    // Assert
    expect(message).toEqual({ key: 'k', header: { source: 'shop' }, payload: { id: 1 } })
  })

  it('leaves a message it only looks at for the step that receives it', async () => {
    // Arrange
    const { write, frame } = bridge()
    const transport = brokerTransport()
    await transport.open(target, root, signal())
    write(frame({ id: 1 }))

    // Act
    const seen = await transport.receive(target, root, undefined, signal(), new Set())
    const received = await transport.receive(target, root, undefined, signal())

    // Assert
    expect([seen.payload, received.payload]).toEqual([{ id: 1 }, { id: 1 }])
  })

  it('goes on to the next message for one who looks again, and leaves them all', async () => {
    // Arrange
    const { write, frame } = bridge()
    const transport = brokerTransport()
    await transport.open(target, root, signal())
    write(frame({ id: 1 }) + frame({ id: 2 }))
    const seen = new Set()

    // Act
    const looked = [await transport.receive(target, root, undefined, signal(), seen), await transport.receive(target, root, undefined, signal(), seen)]
    const received = [await transport.receive(target, root, undefined, signal()), await transport.receive(target, root, undefined, signal())]

    // Assert
    expect(looked.map((message) => message.payload)).toEqual([{ id: 1 }, { id: 2 }])
    expect(received).toEqual(looked)
  })

  it('delivers a message that arrives while waiting, and each one once', async () => {
    // Arrange
    const { write, frame } = bridge()
    const transport = brokerTransport()
    await transport.open(target, root, signal())

    // Act
    const first = transport.receive(target, root, undefined, signal())
    await settle()
    write(frame({ id: 1 }) + frame({ id: 2 }))
    const second = transport.receive(target, root, undefined, signal())

    // Assert
    expect([(await first).payload, (await second).payload]).toEqual([{ id: 1 }, { id: 2 }])
  })

  it('puts frames split across chunks back together, characters included', async () => {
    // Arrange
    const { write, frame, encoder } = bridge()
    const transport = brokerTransport()
    await transport.open(target, root, signal())

    // Act: one byte at a time splits the frame's end and the two bytes of `ż` alike.
    for (const byte of encoder.encode(frame({ name: 'żółw' }) + frame('plain'))) {
      write(new Uint8Array([byte]))
    }
    const messages = [await transport.receive(target, root, undefined, signal()), await transport.receive(target, root, undefined, signal())]

    // Assert
    expect(messages.map((message) => message.payload)).toEqual([{ name: 'żółw' }, 'plain'])
  })

  it('keeps a payload that is not JSON as text', async () => {
    // Arrange
    const { write, frame } = bridge()
    const transport = brokerTransport()
    await transport.open(target, root, signal())
    write(frame(null, { payload: 'hello' }))

    // Act
    const message = await transport.receive(target, root, undefined, signal())

    // Assert
    expect(message.payload).toBe('hello')
  })

  it.each([
    ['its key', { id: 0 }, { key: 'wanted' }],
    ['a header', { id: 0 }, { headers: { correlationId: 'wanted' } }],
    ['a value of its payload', { order: { id: 'wanted' } }, {}],
  ])('picks the message correlated by %s, and keeps the others', async (_, payload, details) => {
    // Arrange
    const { write, frame } = bridge()
    const transport = brokerTransport()
    await transport.open(target, root, signal())
    write(frame({ id: 'other' }) + frame(payload, details))

    // Act
    const correlated = await transport.receive(target, root, 'wanted', signal())
    const next = await transport.receive(target, root, undefined, signal())

    // Assert
    expect(correlated.payload).toEqual(payload)
    expect(next.payload).toEqual({ id: 'other' })
  })

  it('ignores what is older than the run', async () => {
    // Arrange
    const { write, frame } = bridge()
    // The time the bridge takes to answer belongs to the run too: none here, or the old message may be part of it.
    const clock = vi.spyOn(Date, 'now').mockReturnValue(NOW)
    const transport = brokerTransport()
    await transport.open(target, root, signal())
    clock.mockRestore()
    write(frame({ id: 'old' }, { timestamp: new Date(NOW - 1).toISOString() }) + frame({ id: 'new' }, { timestamp: new Date(NOW).toISOString() }))

    // Act
    const message = await transport.receive(target, root, undefined, signal())

    // Assert
    expect(message.payload).toEqual({ id: 'new' })
  })

  it.each([
    ['by the clock of the bridge', {}],
    ['by its own, when the bridge gives no time', { dated: false }],
  ])('keeps what was sent during the run before its first channel was opened, %s', async (_, details) => {
    // Arrange: the address is only known three seconds into the run, and the browser is an hour ahead of the bridge.
    const { write, frame } = bridge(details)
    const ahead = 'dated' in details ? 0 : 3_600_000
    const clock = vi.spyOn(Date, 'now').mockReturnValue(NOW - 3000 + ahead)
    const transport = brokerTransport()
    clock.mockReturnValue(NOW + ahead)
    await transport.open(target, root, signal())
    clock.mockRestore()
    write(frame({ id: 'old' }, { timestamp: new Date(NOW - 4001).toISOString() }) + frame({ id: 'early' }, { timestamp: new Date(NOW - 2000).toISOString() }))

    // Act
    const message = await transport.receive(target, root, undefined, signal())

    // Assert
    expect(message.payload).toEqual({ id: 'early' })
  })

  it('fails with what an error frame says, after the messages before it', async () => {
    // Arrange
    const { write, frame } = bridge()
    const transport = brokerTransport()
    await transport.open(target, root, signal())
    write(`${frame({ id: 1 })}event: error\ndata: {"error":"Broker transport failure"}\n\n`)
    await settle()

    // Act
    const message = await transport.receive(target, root, undefined, signal())
    const act = transport.receive(target, root, undefined, signal())

    // Assert
    expect(message.payload).toEqual({ id: 1 })
    await expect(act).rejects.toThrow('Stopped listening on orders: Broker transport failure')
  })

  it('fails a step that waits when the bridge closes the connection', async () => {
    // Arrange
    const { streams } = bridge()
    const transport = brokerTransport()
    await transport.open(target, root, signal())

    // Act
    const act = transport.receive(target, root, undefined, signal())
    streams[0]!.close()

    // Assert
    await expect(act).rejects.toThrow('the bridge closed the connection')
  })

  it('stops waiting when it is aborted, with the reason, and can be received from again', async () => {
    // Arrange
    const { write, frame } = bridge()
    const transport = brokerTransport()
    await transport.open(target, root, signal())
    const controller = new AbortController()

    // Act
    const act = transport.receive(target, root, undefined, controller.signal)
    await settle()
    controller.abort(new Error('No matching message within 1 s'))

    // Assert
    await expect(act).rejects.toThrow('No matching message within 1 s')
    write(frame({ id: 'late' }))
    expect((await transport.receive(target, root, undefined, signal())).payload).toEqual({ id: 'late' })
  })

  it('gives the reason of the run ending when that closes the stream too', async () => {
    // Arrange
    bridge()
    const transport = brokerTransport()
    const controller = new AbortController()
    await transport.open(target, root, controller.signal)

    // Act
    const act = transport.receive(target, root, undefined, controller.signal)
    await settle()
    controller.abort(new Error('Stopped by the user'))

    // Assert
    await expect(act).rejects.toThrow('Stopped by the user')
  })

  it('refuses to receive from a channel it does not listen on', async () => {
    // Arrange
    bridge()

    // Act
    const act = brokerTransport().receive(target, root, undefined, signal())

    // Assert
    await expect(act).rejects.toThrow('Nothing listens on orders')
  })

  it.each([
    ['no connection for its protocol', [{ name: 'm', protocol: 'mqtt' }], 'no connection for kafka'],
    ['none named like the only server, though there is just one', [{ name: 'west', protocol: 'kafka' }], 'no kafka connection named like a kafka server of channel “orderPlaced” (main), only west'],
  ])('says when the bridge has %s', async (_, connections, message) => {
    // Arrange
    bridge({ connections })

    // Act
    const act = brokerTransport().open(target, root, signal())

    // Assert
    await expect(act).rejects.toThrow(message)
  })

  it('uses the one connection there is for a document without servers, and refuses to pick from several', async () => {
    // Arrange
    const serverless = { asyncapi: '3.0.0' }
    const { published } = bridge({ connections: [{ name: 'any', protocol: 'kafka' }] })
    await brokerTransport().send(target, serverless, { header: {}, payload: {} }, signal())
    bridge({ connections: [{ name: 'a', protocol: 'kafka' }, { name: 'b', protocol: 'kafka' }] })

    // Act
    const act = brokerTransport().send(target, serverless, { header: {}, payload: {} }, signal())

    // Assert
    await expect(act).rejects.toThrow('several connections for kafka')
    expect(published).toMatchObject([{ connection: 'any' }])
  })

  it('picks the connection named like a server of the document', async () => {
    // Arrange
    bridge({ connections: [{ name: 'other', protocol: 'kafka' }, { name: 'main', protocol: 'kafka' }] })

    // Act
    await brokerTransport('/custom/').open(target, root, signal())

    // Assert
    expect(fetchMock.mock.calls.at(-1)![0]).toBe('https://page.test/custom/tail?connection=main&channel=orders')
  })

  const east = { $ref: '#/servers/east' }
  const twoBrokers = { asyncapi: '3.0.0', servers: { east: { host: 'east:9092', protocol: 'kafka' }, west: { host: 'west:9092', protocol: 'kafka' } } }
  const onServers = (...servers: unknown[]): ChannelTarget => ({ ...target, channel: { ...target.channel, servers } as ChannelTarget['channel'] })

  it.each([
    ['a reference', east],
    ['a copy Scalar resolved', { host: 'east:9092', protocol: 'kafka' }],
  ])('publishes to the broker the channel is on, named by %s', async (_, server) => {
    // Arrange
    const { published } = bridge({ connections: [{ name: 'west', protocol: 'kafka' }, { name: 'east', protocol: 'kafka' }] })

    // Act
    await brokerTransport().send(onServers(server), twoBrokers, { header: {}, payload: {} }, signal())

    // Assert
    expect(published).toMatchObject([{ connection: 'east' }])
  })

  it.each([
    ['its server has no connection, though there is just one', onServers(east), [{ name: 'west', protocol: 'kafka' }], 'no kafka connection named like a kafka server of channel “orderPlaced” (east), only west'],
    ['it is on two servers with a connection', onServers(east, { $ref: '#/servers/west' }), [{ name: 'west', protocol: 'kafka' }, { name: 'east', protocol: 'kafka' }], 'several connections channel “orderPlaced” may mean (west, east)'],
    ['it names no server and none of the document’s has a connection', target, [{ name: 'other', protocol: 'kafka' }], 'no kafka connection named like a kafka server of channel “orderPlaced”'],
    ['it names no server and the document has two', target, [{ name: 'west', protocol: 'kafka' }, { name: 'east', protocol: 'kafka' }], 'the channel has to name one server'],
    ['its server is not in the document', onServers({ $ref: '#/servers/north' }), [{ name: 'west', protocol: 'kafka' }], '(north), only west'],
  ])('publishes nothing when %s', async (_, channel, connections, message) => {
    // Arrange
    const { published } = bridge({ connections })

    // Act
    const act = brokerTransport().send(channel, twoBrokers, { header: {}, payload: {} }, signal())

    // Assert
    await expect(act).rejects.toThrow(message)
    expect(published).toEqual([])
  })

  const same = { host: 'broker:9092', protocol: 'kafka' }
  it.each([
    ['references to both', [east, { $ref: '#/servers/west' }]],
    ['a copy of each', [{ ...same }, { ...same }]],
    ['a copy of one, which may be either', [{ ...same }]],
  ])('publishes nothing when two servers are defined the same and the channel has %s', async (_, servers) => {
    // Arrange
    const { published } = bridge({ connections: [{ name: 'east', protocol: 'kafka' }, { name: 'west', protocol: 'kafka' }] })

    // Act
    const act = brokerTransport().send(onServers(...servers), { asyncapi: '3.0.0', servers: { east: { ...same }, west: { ...same } } }, { header: {}, payload: {} }, signal())

    // Assert
    await expect(act).rejects.toThrow('several connections channel “orderPlaced” may mean (east, west)')
    expect(published).toEqual([])
  })

  it.each([
    ['the order of the first', [{ host: 'broker:9092', protocol: 'kafka', tags: [{ name: 'eu' }] }]],
    ['the order of the second', [{ tags: [{ name: 'eu' }], protocol: 'kafka', host: 'broker:9092' }]],
    ['a property without a value', [{ host: 'broker:9092', protocol: 'kafka', tags: [{ name: 'eu' }], title: undefined }]],
    ['a copy of each', [{ host: 'broker:9092', protocol: 'kafka', tags: [{ name: 'eu' }] }, { tags: [{ name: 'eu' }], protocol: 'kafka', host: 'broker:9092' }]],
  ])('publishes nothing when two servers only differ in how they are written, and the channel has %s', async (_, servers) => {
    // Arrange
    const { published } = bridge({ connections: [{ name: 'east', protocol: 'kafka' }, { name: 'west', protocol: 'kafka' }] })
    const document = {
      asyncapi: '3.0.0',
      servers: { east: { host: 'broker:9092', protocol: 'kafka', tags: [{ name: 'eu' }] }, west: { tags: [{ $ref: '#/components/tags/eu' }], protocol: 'kafka', host: 'broker:9092' } },
      components: { tags: { eu: { name: 'eu' } } },
    }

    // Act
    const act = brokerTransport().send(onServers(...servers), document, { header: {}, payload: {} }, signal())

    // Assert
    await expect(act).rejects.toThrow('several connections channel “orderPlaced” may mean (east, west)')
    expect(published).toEqual([])
  })

  it('tells servers apart by the order of a list', async () => {
    // Arrange
    const { published } = bridge({ connections: [{ name: 'east', protocol: 'kafka' }, { name: 'west', protocol: 'kafka' }] })
    const tagged = (...names: string[]) => ({ ...same, tags: names.map((name) => ({ name })) })

    // Act
    await brokerTransport().send(onServers(tagged('b', 'a')), { asyncapi: '3.0.0', servers: { east: tagged('a', 'b'), west: tagged('b', 'a') } }, { header: {}, payload: {} }, signal())

    // Assert
    expect(published).toMatchObject([{ connection: 'west' }])
  })

  describe('with servers of several protocols', () => {
    const west = { $ref: '#/servers/west' }
    const mixed = { asyncapi: '3.0.0', servers: { east: { host: 'east:9092', protocol: 'kafka-secure' }, west: { host: 'west:1883', protocol: 'mqtt' } } }

    it.each([
      ['the channel is on all of them', target, '(east)'],
      ['the channel names both', onServers(east, west), '(east)'],
      ['the channel names a copy of both', onServers(mixed.servers.east, mixed.servers.west), '(east)'],
      ['the channel only names the one of another protocol', onServers(west), '(west)'],
    ])('publishes nothing to a connection named like the server of another protocol, when %s', async (_, channel, servers) => {
      // Arrange
      const { published } = bridge({ connections: [{ name: 'west', protocol: 'kafka' }] })

      // Act
      const act = brokerTransport().send(channel, mixed, { header: {}, payload: {} }, signal())

      // Assert
      await expect(act).rejects.toThrow(`no kafka connection named like a kafka server of channel “orderPlaced” ${servers}, only west`)
      expect(published).toEqual([])
    })

    it('publishes to the one of the channel’s protocol, over TLS or not', async () => {
      // Arrange
      const { published } = bridge({ connections: [{ name: 'west', protocol: 'kafka' }, { name: 'west', protocol: 'mqtt' }, { name: 'east', protocol: 'kafka' }] })

      // Act
      await brokerTransport().send(target, mixed, { header: {}, payload: {} }, signal())

      // Assert
      expect(published).toMatchObject([{ connection: 'east' }])
    })
  })

  it('keeps the credentials in the query out of the error when the bridge cannot be reached', async () => {
    // Arrange
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))

    // Act
    const act = brokerTransport(undefined, () => ({ header: {}, query: { apiKey: 'secret' }, schemes: ['key'] })).open(target, root, signal())

    // Assert
    await expect(act).rejects.toThrow(`No response from ${base}/connections: `)
  })

  it('refuses a channel that is on no broker', async () => {
    // Arrange
    bridge()

    // Act
    const act = brokerTransport().open({ ...target, channel: { address: 'hub' } }, { servers: { web: { protocol: 'ws' } } }, signal())

    // Assert
    await expect(act).rejects.toThrow('“orderPlaced”: it is not a SignalR hub, nor on a Kafka, MQTT or AMQP broker')
  })

  it('says what the app needs when there is no bridge, and tries again the next time', async () => {
    // Arrange
    fetchMock.mockResolvedValueOnce(reply('Not found', { status: 404, type: 'text/plain' }))
    const transport = brokerTransport()

    // Act
    const act = transport.open(target, root, signal())

    // Assert
    await expect(act).rejects.toThrow('(HTTP 404). The app needs AddScalarBrokerBridge and MapScalarBrokerAssets')
    const { published } = bridge()
    await transport.send(target, root, { header: {}, payload: 1 }, signal())
    expect(published).toHaveLength(1)
  })

  describe('while the bridge has not said which connections it has', () => {
    /** Answers the first request for them when told to, or not at all; the ones after it right away. */
    const slowBridge = () => {
      const { published } = bridge()
      const rest = fetchMock.getMockImplementation()!
      let arrive!: () => void
      const requests: AbortSignal[] = []
      fetchMock.mockImplementation(async (url, init) => {
        if (url.endsWith('/connections')) {
          requests.push(init.signal!)
          if (requests.length === 1) {
            await new Promise<void>((resolve, reject) => {
              arrive = resolve
              init.signal!.addEventListener('abort', () => reject(init.signal!.reason))
            })
          }
        }
        return rest(url, init)
      })
      return { published, requests, arrive: () => arrive() }
    }

    it('stops waiting when a step’s own time is up, and lets the others wait on', async () => {
      // Arrange
      const { published, requests, arrive } = slowBridge()
      const transport = brokerTransport()
      const opening = transport.open(target, root, signal())
      const step = new AbortController()
      const sending = transport.send(target, root, { header: {}, payload: {} }, step.signal)

      // Act
      step.abort(new Error('No answer within 0.05 s'))
      await expect(sending).rejects.toThrow('No answer within 0.05 s')
      const kept = !requests[0]!.aborted
      arrive()
      await opening
      await transport.send(target, root, { header: {}, payload: { id: 1 } }, signal())

      // Assert
      expect(kept).toBe(true)
      expect(requests).toHaveLength(1)
      expect(published).toMatchObject([{ payload: '{"id":1}' }])
    })

    it('ends the request with the last step waiting for it, and asks again for the next', async () => {
      // Arrange
      const { published, requests } = slowBridge()
      const transport = brokerTransport()
      const step = new AbortController()
      const sending = transport.send(target, root, { header: {}, payload: {} }, step.signal)

      // Act
      step.abort(new Error('Stopped'))
      await expect(sending).rejects.toThrow('Stopped')
      const ended = requests[0]!.aborted
      await transport.send(target, root, { header: {}, payload: { id: 2 } }, signal())

      // Assert
      expect(ended).toBe(true)
      expect(published).toMatchObject([{ payload: '{"id":2}' }])
      expect(requests).toHaveLength(2)
    })
  })

  it('publishes a message through the bridge', async () => {
    // Arrange
    const { published } = bridge()

    // Act
    await brokerTransport().send(target, root, { header: { a: 'b' }, payload: { id: 1 }, key: 'k' }, signal())

    // Assert
    expect(fetchMock.mock.calls.at(-1)![0]).toBe(`${base}/publish`)
    expect(published).toEqual([{ connection: 'main', channel: 'orders', payload: '{"id":1}', key: 'k', headers: { a: 'b' } }])
  })

  it('says why the bridge refuses a message', async () => {
    // Arrange
    fetchMock.mockImplementation(async (url) =>
      url.endsWith('/connections') ? reply('[{"name":"main","protocol":"kafka"}]') : reply('{"title":"Bad Gateway","detail":"The broker rejected the publish: down"}', { status: 502 }),
    )

    // Act
    const act = brokerTransport().send(target, root, { header: {}, payload: {} }, signal())

    // Assert
    await expect(act).rejects.toThrow('Cannot send to orders: The broker rejected the publish: down')
  })
})
