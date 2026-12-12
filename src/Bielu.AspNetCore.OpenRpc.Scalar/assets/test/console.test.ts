// @vitest-environment happy-dom
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import OpenRpcDocumentView from '../src/components/OpenRpcDocument.vue'
import OpenRpcMethod from '../src/components/OpenRpcMethod.vue'
import OpenRpcConsole from '../src/components/console/OpenRpcConsole.vue'
import OpenRpcTryIt from '../src/components/console/OpenRpcTryIt.vue'
import { closeAllConnections } from '../src/helpers/jsonrpc-connections'
import { traverseOpenRpcDocument } from '../src/helpers/navigation'
import { methodEntries, resolveMethod, type ResolvedMethod } from '../src/helpers/resolve'
import type { FetchLike } from '../src/helpers/jsonrpc-transport'
import type { OpenRpcDocument } from '../src/types'
import calculatorJson from './fixtures/calculator.openrpc.json'
import refs from './fixtures/refs.openrpc.json'
import { fakeSockets } from './support/fake-socket'

const calculator = calculatorJson as unknown as OpenRpcDocument

let wrapper: VueWrapper | undefined
afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
  closeAllConnections()
})

/** Resolves a Method Object written inline (servers included), as the method view does. */
const method = (raw: Record<string, unknown>, document: unknown = {}): ResolvedMethod => {
  const resolution = resolveMethod(document, raw)
  if (!resolution.ok) throw new Error('unresolved')
  return resolution.value
}

const addRaw = {
  name: 'add',
  params: [
    { name: 'a', required: true, schema: { type: 'number' } },
    { name: 'b', required: true, schema: { type: 'number' } },
  ],
  result: { name: 'sum', schema: { type: 'number' } },
  servers: [{ name: 'local', url: 'ws://localhost:5280/rpc' }],
}
const add = method(addRaw)

const render = async (props: Record<string, unknown>) => {
  wrapper = mount(OpenRpcConsole, { attachTo: document.body, props })
  await flushPromises()
  return wrapper
}

const params = (view: VueWrapper) => (view.find('.bo-console-params textarea').element as HTMLTextAreaElement).value

const setParams = async (view: VueWrapper, text: string) => {
  await view.find('.bo-console-params textarea').setValue(text)
}

describe('OpenRpcConsole', () => {
  it('Console_PrefillsAnObjectSkeletonAndShowsTheServerUrl', async () => {
    // Act
    const view = await render({ method: add })

    // Assert
    expect(JSON.parse(params(view))).toEqual({ a: 0, b: 0 })
    expect((view.find('.bo-console-url input').element as HTMLInputElement).value).toBe('ws://localhost:5280/rpc')
    expect(view.find('.bo-console-transport').text()).toBe('WebSocket · idle')
    expect(view.find('.bo-console-shape').exists()).toBe(true)
  })

  it('Console_PrefillsFromTheFirstExampleAndSwitchesExamples', async () => {
    // Arrange
    const withExamples = method({
      ...addRaw,
      paramStructure: 'by-position',
      examples: [
        { name: 'one', params: [{ name: 'a', value: 1 }, { name: 'b', value: 2 }] },
        { name: 'two', params: [{ name: 'a', value: 5 }] },
      ],
    })

    // Act
    const view = await render({ method: withExamples })
    const first = JSON.parse(params(view))
    await view.find('.bo-console-example').setValue('1')
    await flushPromises()

    // Assert
    expect(first).toEqual([1, 2])
    expect(JSON.parse(params(view))).toEqual([5])
    expect(view.find('.bo-console-shape').exists()).toBe(false)
  })

  it('Console_TogglesBetweenObjectAndArray', async () => {
    // Arrange
    const view = await render({ method: add })
    await setParams(view, '{"a":1,"b":2}')

    // Act
    await view.find('.bo-console-shape').trigger('click')
    const asArray = JSON.parse(params(view))
    await view.find('.bo-console-shape').trigger('click')

    // Assert
    expect(asArray).toEqual([1, 2])
    expect(JSON.parse(params(view))).toEqual({ a: 1, b: 2 })
  })

  it('Console_LargeNumericParams_SurviveReshapingAndBothTransports', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const fetch = vi.fn<FetchLike>().mockResolvedValue({ ok: true, status: 204, text: async () => '' })
    const view = await render({
      method: method({
        ...addRaw,
        result: undefined,
        servers: [{ url: 'http://localhost/rpc' }, { url: 'ws://localhost/rpc' }],
      }),
      createSocket,
      fetch,
    })
    await setParams(view, '{"a":{"id":9007199254740993},"b":0.1234567890123456789}')

    // Act
    await view.find('.bo-console-shape').trigger('click')
    await view.find('.bo-console-send').trigger('click')
    await flushPromises()
    const httpOutcome = view.find('.bo-console-response').attributes('data-kind')
    await view.find('.bo-console-url input').setValue('ws://localhost/rpc')
    await view.find('.bo-console-send').trigger('click')
    sockets[0]!.open()
    await flushPromises()

    // Assert
    const body = '{"jsonrpc":"2.0","method":"add","params":[{"id":9007199254740993},0.1234567890123456789]}'
    expect(fetch.mock.calls[0]?.[1].body).toBe(body)
    expect(httpOutcome).toBe('sent')
    expect(sockets[0]!.sent).toEqual([body])
    expect(view.find('.bo-console-notification').attributes('disabled')).toBeDefined()
    expect(view.find('.bo-console-response').attributes('data-kind')).toBe('sent')
  })

  it('Console_InvalidJson_IsNotSent', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const view = await render({ method: add, createSocket })
    await setParams(view, '{ nope')

    // Act
    await view.find('.bo-console-send').trigger('click')
    await view.find('.bo-console-shape').trigger('click')
    await flushPromises()

    // Assert
    expect(view.find('.bo-console-editor-error').text()).toMatch(/not valid JSON/)
    expect(sockets).toHaveLength(0)
  })

  it('Console_OverWebSocket_ConnectsSendsAndShowsTheResult', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const view = await render({ method: add, createSocket })
    await setParams(view, '{"a":1,"b":2}')

    // Act
    await view.find('.bo-console-send').trigger('click')
    sockets[0]!.open()
    await flushPromises()
    const request = sockets[0]!.requests[0]!
    sockets[0]!.receive({ jsonrpc: '2.0', result: 3, id: request.id })
    await flushPromises()

    // Assert
    expect(request).toMatchObject({ jsonrpc: '2.0', method: 'add', params: { a: 1, b: 2 } })
    expect(view.find('.bo-console-response').attributes('data-kind')).toBe('result')
    expect(view.find('.bo-console-response pre').text()).toBe('3')
    expect(view.find('.bo-console-transport').text()).toBe('WebSocket · open')
    expect(view.find('.bo-console-disconnect').exists()).toBe(true)
    const log = view.findAll('.bo-console-log-entry').map((entry) => entry.attributes('data-dir'))
    expect(log).toContain('out')
    expect(log).toContain('in')
  })

  it('Console_ErrorResponse_ShowsCodeMessageAndData', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const view = await render({ method: add, createSocket })
    const connecting = view.find('.bo-console-connect').trigger('click')
    sockets[0]!.open()
    await connecting
    await flushPromises()

    // Act
    await view.find('.bo-console-send').trigger('click')
    await flushPromises()
    sockets[0]!.receive({ jsonrpc: '2.0', error: { code: 1, message: 'Division by zero.', data: { b: 0 } }, id: sockets[0]!.requests[0]!.id })
    await flushPromises()

    // Assert
    const response = view.find('.bo-console-response')
    expect(response.attributes('data-kind')).toBe('error')
    expect(response.text()).toContain('Error 1')
    expect(response.find('.bo-console-error-message').text()).toBe('Division by zero.')
    expect(response.text()).toContain('"b": 0')
  })

  it('Console_Notification_SendsNoIdAndExpectsNoResponse', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const view = await render({ method: add, createSocket })
    await view.find('.bo-console-notification').setValue(true)

    // Act
    await view.find('.bo-console-send').trigger('click')
    sockets[0]!.open()
    await flushPromises()

    // Assert
    expect(sockets[0]!.requests[0]).not.toHaveProperty('id')
    expect(view.find('.bo-console-response').attributes('data-kind')).toBe('sent')
  })

  it('Console_ServerNotificationsAndDisconnect_AreLogged', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const view = await render({ method: add, createSocket })
    const connecting = view.find('.bo-console-connect').trigger('click')
    sockets[0]!.open()
    await connecting
    await flushPromises()

    // Act
    sockets[0]!.receive({ jsonrpc: '2.0', method: 'tick', params: [1] })
    sockets[0]!.receive({ jsonrpc: '2.0', method: 'ask', id: 9 })
    sockets[0]!.receive({ jsonrpc: '2.0', error: { code: -32700, message: 'Parse error' }, id: null })
    sockets[0]!.receive('garbage')
    await view.find('.bo-console-disconnect').trigger('click')
    await flushPromises()

    // Assert
    const text = view.find('.bo-console-log').text()
    expect(text).toContain('Notification from the server')
    expect(text).toContain('Request from the server')
    expect(text).toContain('Answers no waiting call')
    expect(text).toContain('Not JSON: garbage')
    expect(view.find('.bo-console-transport').text()).toBe('WebSocket · closed')

    // Act: clear the log
    await view.find('.bo-console-log button').trigger('click')

    // Assert
    expect(view.findAll('.bo-console-log-entry')).toHaveLength(0)
  })

  it('Console_ConnectRefused_LogsAndFailsTheCall', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const view = await render({ method: add, createSocket })

    // Act
    await view.find('.bo-console-send').trigger('click')
    sockets[0]!.drop(1006, 'refused')
    await flushPromises()

    // Assert
    expect(view.find('.bo-console-response').attributes('data-kind')).toBe('failure')
    expect(view.find('.bo-console-response').text()).toContain('Could not connect to ws://localhost:5280/rpc.')
  })

  it('Console_OverHttp_PostsAndChecksTheConnectionWithRpcDiscover', async () => {
    // Arrange
    const fetch = vi.fn<FetchLike>(async (_url, init) => {
      const request = JSON.parse(init.body)
      const result =
        request.method === 'rpc.discover' ? { openrpc: '1.4.0', info: { title: 'Calculator', version: '1.0.0' }, methods: [{}, {}] } : 3
      return { ok: true, status: 200, text: async () => JSON.stringify({ jsonrpc: '2.0', result, id: request.id }) }
    })
    const twoServers = method({
      ...addRaw,
      servers: [
        { name: 'ws', url: 'ws://localhost:5280/rpc' },
        { name: 'http', url: 'http://{host}/rpc', variables: { host: { default: 'localhost:5000' } } },
      ],
    })
    const view = await render({ method: twoServers, fetch })

    // Act
    await view.find('.bo-console-server-select').setValue('1')
    await flushPromises()
    const url = (view.find('.bo-console-url input').element as HTMLInputElement).value
    await view.find('.bo-console-check').trigger('click')
    await flushPromises()
    await view.find('.bo-console-send').trigger('click')
    await flushPromises()

    // Assert
    expect(url).toBe('http://localhost:5000/rpc')
    expect(view.find('.bo-console-transport').text()).toBe('HTTP POST')
    expect(view.find('.bo-console-check-outcome').text()).toMatch(/^Reachable: rpc\.discover answered with Calculator 1\.0\.0, 2 methods \(\d+ ms\)\.$/)
    expect(fetch.mock.calls.map(([target]) => target)).toEqual(['http://localhost:5000/rpc', 'http://localhost:5000/rpc'])
    expect(view.find('.bo-console-response').text()).toContain('HTTP 200')
  })

  it('Console_UrlChangedWhileConnecting_SendsOnTheOriginalConnection', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const fetch = vi.fn<FetchLike>()
    const view = await render({ method: add, createSocket, fetch })
    await setParams(view, '{"a":1,"b":2}')

    // Act
    await view.find('.bo-console-send').trigger('click')
    await view.find('.bo-console-url input').setValue('http://elsewhere/rpc')
    sockets[0]!.open()
    await flushPromises()
    const request = sockets[0]!.requests[0]!
    sockets[0]!.receive({ jsonrpc: '2.0', result: 3, id: request.id })
    await flushPromises()

    // Assert
    expect(sockets[0]!.url).toBe('ws://localhost:5280/rpc')
    expect(request).toMatchObject({ method: 'add', params: { a: 1, b: 2 } })
    expect(fetch).not.toHaveBeenCalled()
    expect(view.find('.bo-console-response').attributes('data-kind')).toBe('result')
  })

  it('Console_OverWebSocket_UsesTheConsolesTimeout', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const view = await render({ method: add, createSocket, timeoutMs: 20 })

    // Act
    await view.find('.bo-console-send').trigger('click')
    sockets[0]!.open()

    // Assert
    await vi.waitFor(() => expect(view.find('.bo-console-response').text()).toContain('No response within 20 ms.'))
  })

  it('Console_ChangedParamStructure_ResetsTheEditorShape', async () => {
    // Arrange
    const view = await render({ method: method({ ...addRaw, paramStructure: 'by-name' }) })
    const before = JSON.parse(params(view))

    // Act
    await view.setProps({ method: method({ ...addRaw, paramStructure: 'by-position' }) })
    await flushPromises()

    // Assert
    expect(before).toEqual({ a: 0, b: 0 })
    expect(JSON.parse(params(view))).toEqual([0, 0])
  })

  it('Console_UrlChanged_ClearsTheConnectionCheck', async () => {
    // Arrange
    let answer: (() => void) | undefined
    const fetch: FetchLike = (_url, init) =>
      new Promise((resolve) => {
        const request = JSON.parse(init.body)
        answer = () =>
          resolve({ ok: true, status: 200, text: async () => JSON.stringify({ jsonrpc: '2.0', result: { methods: [] }, id: request.id }) })
      })
    const view = await render({ method: method({ ...addRaw, servers: [{ url: 'http://a/rpc' }] }), fetch })
    await view.find('.bo-console-check').trigger('click')
    answer!()
    await flushPromises()
    const checked = view.find('.bo-console-check-outcome').exists()

    // Act: a new URL clears the result, and a check still running for the old one does not publish.
    await view.find('.bo-console-url input').setValue('http://b/rpc')
    const cleared = view.find('.bo-console-check-outcome').exists()
    await view.find('.bo-console-url input').setValue('http://a/rpc')
    await view.find('.bo-console-check').trigger('click')
    await view.find('.bo-console-url input').setValue('http://c/rpc')
    answer!()
    await flushPromises()

    // Assert
    expect(checked).toBe(true)
    expect(cleared).toBe(false)
    expect(view.find('.bo-console-check-outcome').exists()).toBe(false)
  })

  it('Console_EditedVariable_ChangesTheUrl', async () => {
    // Arrange
    const withVariables = method({
      ...addRaw,
      servers: [{ url: 'wss://{host}/rpc', variables: { host: { default: 'a.example' }, env: { default: 'prod', enum: ['prod', 'test'] } } }],
    })
    const view = await render({ method: withVariables })

    // Act
    await view.find('input.bo-console-variable, .bo-console-variable input').setValue('b.example')
    await view.find('select.bo-console-variable').setValue('test')
    await flushPromises()

    // Assert
    expect((view.find('.bo-console-url input').element as HTMLInputElement).value).toBe('wss://b.example/rpc')
  })

  it('Console_CheckConnectionFailures_SayWhy', async () => {
    // Arrange
    let mode: 'error' | 'down' = 'error'
    const fetch: FetchLike = async (_url, init) => {
      if (mode === 'down') throw new TypeError('Failed to fetch')
      const { id } = JSON.parse(init.body)
      const body = JSON.stringify({ jsonrpc: '2.0', error: { code: -32601, message: 'Method not found' }, id })
      return { ok: true, status: 200, text: async () => body }
    }
    const view = await render({ method: method({ ...addRaw, servers: [{ url: 'http://x' }] }), fetch })

    // Act
    await view.find('.bo-console-check').trigger('click')
    await flushPromises()
    const notFound = view.find('.bo-console-check-outcome').text()
    mode = 'down'
    await view.find('.bo-console-check').trigger('click')
    await flushPromises()

    // Assert
    expect(notFound).toBe('Reachable, but rpc.discover failed: -32601 Method not found.')
    expect(view.find('.bo-console-check-outcome').text()).toMatch(/^Not reachable: .*CORS/)
  })

  it('Console_NoServerOrUnsupportedScheme_SaysSo', async () => {
    // Arrange
    const view = await render({ method: method({ ...addRaw, servers: [] }) })

    // Act
    await view.find('.bo-console-url input').setValue('tcp://localhost:9000')
    await view.find('.bo-console-send').trigger('click')
    await flushPromises()

    // Assert
    expect(view.find('.bo-console-no-server').exists()).toBe(true)
    expect(view.find('.bo-console-transport').text()).toBe('Unsupported URL')
    expect(view.find('.bo-console-response').text()).toContain('The console calls ws://')
  })

  it('Console_Reset_RestoresTheExample', async () => {
    // Arrange
    const view = await render({ method: add })
    await setParams(view, '[]')

    // Act
    await view.find('.bo-console-reset').trigger('click')

    // Assert
    expect(JSON.parse(params(view))).toEqual({ a: 0, b: 0 })
  })
})

describe('OpenRpcTryIt', () => {
  const resolved = (document: unknown, name: string): ResolvedMethod => {
    for (const entry of methodEntries(document)) {
      const resolution = resolveMethod(document, entry)
      if (resolution.ok && resolution.value.name === name) return resolution.value
    }
    throw new Error(name)
  }

  const open = async (document: unknown, name: string, extra: Record<string, unknown> = {}) => {
    wrapper = mount(OpenRpcConsole, { attachTo: globalThis.document.body, props: { document, method: resolved(document, name), ...extra } })
    await flushPromises()
    return wrapper
  }

  it('TryIt_OpensTheConsoleForACalculatorMethod', async () => {
    // Arrange
    wrapper = mount(OpenRpcTryIt, { attachTo: document.body, props: { document: calculator, method: resolved(calculator, 'summarize') } })

    // Act
    const closed = wrapper.find('.bo-console').exists()
    await wrapper.find('.bo-try-it-toggle').trigger('click')

    // Assert
    expect(closed).toBe(false)
    expect(wrapper.find('.bo-try-it-toggle').text()).toBe('Close console')
    expect(JSON.parse((wrapper.find('.bo-console-params textarea').element as HTMLTextAreaElement).value)).toEqual({ values: [0] })
    expect(wrapper.find('.bo-console-shape').exists()).toBe(false)
  })

  it('Console_MethodByRef_PrefillsFromItsExampleAndSends', async () => {
    // Arrange
    const fetch = vi.fn<FetchLike>(async (_url, init) => ({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ jsonrpc: '2.0', result: { id: 42, name: 'Grace' }, id: JSON.parse(init.body).id }),
    }))
    const view = await open(refs, 'getUser', { fetch })

    // Act
    const prefill = JSON.parse(params(view))
    await view.find('.bo-console-send').trigger('click')
    await flushPromises()

    // Assert: the method is defined at #/components/methods/getUser; it uses the document's https server.
    expect(prefill).toEqual({ id: 42 })
    expect(view.find('.bo-console-transport').text()).toBe('HTTP POST')
    expect(fetch.mock.calls[0]![0]).toBe('https://api.example.com/rpc')
    expect(JSON.parse(fetch.mock.calls[0]![1].body)).toMatchObject({ method: 'getUser', params: { id: 42 } })
    expect(view.find('.bo-console-response').attributes('data-kind')).toBe('result')
  })

  it('Console_PairingByRef_IsFollowedAndSentByName', async () => {
    // Arrange
    const fetch = vi.fn<FetchLike>(async (_url, init) => ({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ jsonrpc: '2.0', result: { id: 1 }, id: JSON.parse(init.body).id }),
    }))
    const view = await open(refs, 'createUser', { fetch })

    // Act
    await view.find('.bo-console-send').trigger('click')
    await flushPromises()

    // Assert
    expect(fetch.mock.calls[0]![0]).toBe('https://write.example.com/rpc')
    expect(JSON.parse(fetch.mock.calls[0]![1].body)).toMatchObject({ method: 'createUser', params: { name: 'Ada', age: 36 } })
  })

  it('Console_UnresolvedParam_ShowsTheMarkerAndBlocksSending', async () => {
    // Arrange
    const fetch = vi.fn<FetchLike>()
    const view = await open(refs, 'listUsers', { fetch })

    // Act
    await view.find('.bo-console-send').trigger('click')
    await flushPromises()

    // Assert
    const marker = view.find('.bo-console-unresolved .bo-unresolved')
    expect(marker.text()).toBe('Unresolved reference #/components/contentDescriptors/Loop')
    expect(marker.attributes('data-reason')).toBe('cycle')
    expect(view.find('.bo-console-editor-error').text()).toMatch(/^Not sent: param 1 \(#\/components\/contentDescriptors\/Loop\) could not be resolved/)
    expect(fetch).not.toHaveBeenCalled()
  })

  it('Console_ExampleParamsThatCannotBeRead_AreListed', async () => {
    // Arrange
    const document = {
      openrpc: '1.3.2',
      methods: [
        {
          name: 'm',
          params: [{ name: 'a', schema: { type: 'string' } }, { name: 'b', schema: { type: 'string' } }],
          examples: [{ name: 'gaps', params: [{ $ref: '#/components/examples/Missing' }, { name: 'b', externalValue: 'https://example.com/b.json' }] }],
        },
      ],
    }

    // Act
    const view = await open(document, 'm')

    // Assert
    const gaps = view.find('.bo-console-example-gaps')
    expect(gaps.find('.bo-unresolved').text()).toBe('Unresolved reference #/components/examples/Missing')
    expect(gaps.find('.bo-unresolved').attributes('data-reason')).toBe('missing')
    expect(gaps.text()).toContain('b (externalValue)')
  })

  it('Method_RendersTheTryItControl', async () => {
    // Arrange
    const entry = methodEntries(calculator)[0]

    // Act
    wrapper = mount(OpenRpcMethod, { props: { document: calculator, entry, fallbackName: 'add' } })

    // Assert
    expect(wrapper.find('.bo-try-it-toggle').text()).toBe('Try it')
  })
})

describe('Try it under the page filter', () => {
  it('Filter_HidingAndShowingAMethod_KeepsItsOpenConsoleAndEdits', async () => {
    // Arrange
    wrapper = mount(OpenRpcDocumentView, {
      attachTo: document.body,
      props: {
        document: calculator,
        documentName: 'v1',
        navigation: traverseOpenRpcDocument({ documentName: 'v1', documentId: 'v1', document: calculator as unknown as Record<string, unknown> }),
      },
    })
    await flushPromises()
    const add = () => wrapper!.find('section.bo-method[id="v1/method/add"]')
    await add().find('.bo-try-it-toggle').trigger('click')
    await add().find('.bo-console-params textarea').setValue('{"a":40,"b":2}')

    // Act: filter add out, then clear the filter.
    await wrapper.find('.bo-filter-input').setValue('divide')
    await flushPromises()
    const hidden = (add().element as HTMLElement).style.display
    await wrapper.find('.bo-filter-input').setValue('')
    await flushPromises()

    // Assert: the section was only hidden (v-show), so the console stayed mounted with what was typed.
    expect(hidden).toBe('none')
    expect((add().element as HTMLElement).style.display).toBe('')
    expect(add().find('.bo-console').exists()).toBe(true)
    expect((add().find('.bo-console-params textarea').element as HTMLTextAreaElement).value).toBe('{"a":40,"b":2}')
  })
})
