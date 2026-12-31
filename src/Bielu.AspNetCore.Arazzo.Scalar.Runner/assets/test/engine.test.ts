import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { reactive, readonly, watch } from 'vue'
import { DEFAULT_RECEIVE_TIMEOUT, OPENING_LIMIT, type RunOptions, type RunResult, runWorkflow, type StepRun } from '../src/engine'
import type { Exchange } from '../src/evaluate'
import { addressOf, type ChannelMessage, type ChannelTransport, type HttpCall, type HttpTransport } from '../src/transports'
import type { ArazzoDocument, ArazzoStep, ArazzoWorkflow } from '@bielu/scalar-arazzo/types'

type AnyRecord = Record<string, any>

const get = (operationId: string) => ({ get: { operationId } })
const post = (operationId: string) => ({ post: { operationId } })

const documents: Record<string, unknown> = {
  api: {
    openapi: '3.1.0',
    'x-scalar-original-source-url': 'https://docs.test/openapi.json',
    paths: { '/login': post('login'), '/orders': post('placeOrder'), '/orders/{id}': get('getOrder'), '/a': get('a'), '/b': get('b'), '/c': get('c') },
  },
  hub: {
    asyncapi: '3.0.0',
    'x-scalar-original-source-url': 'https://docs.test/hub.json',
    channels: { chat: { address: 'chat', bindings: { 'x-signalr': {} } } },
    operations: {
      say: { action: 'receive', channel: { $ref: '#/channels/chat' }, bindings: { 'x-signalr': { target: 'Say', direction: 'clientToServer' } } },
      said: { action: 'send', channel: { $ref: '#/channels/chat' }, bindings: { 'x-signalr': { target: 'Said', direction: 'serverToClient' } } },
      left: { action: 'send', channel: { $ref: '#/channels/chat' }, bindings: { 'x-signalr': { target: 'Left', direction: 'serverToClient' } } },
    },
  },
  events: {
    asyncapi: '3.0.0',
    'x-scalar-original-source-url': 'https://docs.test/asyncapi.json',
    channels: { orderPlaced: { address: 'orders' }, stock: { address: 'stock' } },
    operations: {
      onOrderPlaced: { action: 'receive', channel: { $ref: '#/channels/orderPlaced' } },
      onStock: { action: 'receive', channel: { $ref: '#/channels/stock' } },
      reserve: { action: 'send', channel: { $ref: '#/channels/stock' } },
    },
  },
}

const documentOf = (workflows: ArazzoWorkflow[], components?: ArazzoDocument['components']): ArazzoDocument => ({
  arazzo: '1.1.0',
  sourceDescriptions: [
    { name: 'api', url: 'https://docs.test/openapi.json', type: 'openapi' },
    { name: 'events', url: 'https://docs.test/asyncapi.json', type: 'asyncapi' },
    { name: 'hub', url: 'https://docs.test/hub.json', type: 'asyncapi' },
  ],
  workflows,
  components,
})

/** Rejects once the signal is aborted, as a transport that waits does. */
const aborted = (signal: AbortSignal): Promise<never> =>
  new Promise((_, reject) => {
    const stop = () => reject(signal.reason)
    if (signal.aborted) {
      stop()
    }
    signal.addEventListener('abort', stop)
  })

const forever: HttpTransport = ({ signal }) => aborted(signal)

const answer = (statusCode = 200, body: unknown = {}, header: Record<string, string> = {}): Exchange => ({ statusCode, response: { header, body } })

type Answers = Record<string, Exchange | Exchange[] | HttpTransport>

/** What every fake was asked, in order: `POST /orders`, `open orderPlaced`, … */
let log: string[]
let calls: HttpCall[]

/** Answers by operation id: always the same, one after the other (the last one stays), or as a function does. */
const httpWith = (answers: Answers = {}): HttpTransport => {
  const counts: Record<string, number> = {}
  return async (call) => {
    const id = call.target.operation!.operationId as string
    log.push(id)
    calls.push(call)
    const known = answers[id] ?? answer()
    if (typeof known === 'function') {
      return known(call)
    }
    counts[id] = (counts[id] ?? 0) + 1
    return Array.isArray(known) ? known[Math.min(counts[id]!, known.length) - 1]! : known
  }
}

const channelsWith = (overrides: Partial<ChannelTransport> = {}) => {
  const waiting: { correlation: unknown; resolve: (message: ChannelMessage) => void }[] = []
  const channels: ChannelTransport = {
    open: vi.fn(async (target) => void log.push(`open ${target.channelName}`)),
    send: vi.fn(async (target) => void log.push(`send ${target.channelName}`)),
    receive: vi.fn((target, _root, correlation, signal) => {
      log.push(`receive ${target.channelName}`)
      return Promise.race([new Promise<ChannelMessage>((resolve) => waiting.push({ correlation, resolve })), aborted(signal)])
    }),
    ...overrides,
  }
  return { channels, waiting }
}

const start = (workflows: ArazzoWorkflow[], options: Partial<RunOptions> & { answers?: Answers } = {}) => {
  const controller = new AbortController()
  const { answers, ...rest } = options
  const steps: StepRun[] = rest.steps ?? []
  let result: RunResult | undefined
  const done = runWorkflow({
    document: documentOf(workflows),
    documents,
    workflowId: workflows[0]!.workflowId,
    inputs: {},
    http: httpWith(answers),
    channels: channelsWith().channels,
    signal: controller.signal,
    ...rest,
    steps,
  }).then((value) => (result = value))
  return { steps, controller, done, result: () => result }
}

/** Runs to the end, however much time that takes. */
const run = async (...args: Parameters<typeof start>) => {
  const running = start(...args)
  await vi.runAllTimersAsync()
  return { steps: running.steps, result: await running.done }
}

const workflow = (steps: ArazzoStep[], details: Partial<ArazzoWorkflow> = {}): ArazzoWorkflow => ({ workflowId: 'main', steps, ...details })

const statuses = (steps: StepRun[]) => Object.fromEntries(steps.map((step) => [step.path, step.status]))

const LIVE = ['pending', 'running', 'waiting']

beforeEach(() => {
  vi.useFakeTimers()
  vi.setSystemTime('2026-01-01T12:00:00Z')
  log = []
  calls = []
})

afterEach(() => {
  // Nothing may be left waiting once a run is over.
  expect(vi.getTimerCount()).toBe(0)
  vi.useRealTimers()
})

describe('runWorkflow: the way through', () => {
  const checkout = workflow(
    [
      {
        stepId: 'signIn',
        operationId: 'login',
        requestBody: { payload: { user: '$inputs.user' } },
        outputs: { token: '$response.body#/token' },
      },
      {
        stepId: 'order',
        operationId: 'placeOrder',
        parameters: [{ name: 'Authorization', in: 'header', value: 'Bearer {$steps.signIn.outputs.token}' }],
        successCriteria: [{ condition: '$statusCode == 201' }],
        outputs: { id: '$response.body#/id' },
      },
      {
        stepId: 'placed',
        operationId: 'onOrderPlaced',
        correlationId: '$steps.order.outputs.id',
        outputs: { status: '$message.payload#/status' },
      },
      { stepId: 'check', operationId: 'getOrder', parameters: [{ name: 'id', in: 'path', value: '$steps.order.outputs.id' }] },
    ],
    { outputs: { status: '$steps.placed.outputs.status', id: '$steps.order.outputs.id' } },
  )
  const answers = { login: answer(200, { token: 't0k' }), placeOrder: answer(201, { id: 7 }) }

  it('goes from HTTP to a message and back', async () => {
    // Arrange
    const { channels, waiting } = channelsWith()
    const running = start([checkout], { answers, channels, inputs: { user: 'ada' } })

    // Act
    await vi.advanceTimersByTimeAsync(1000)
    const whileWaiting = { status: running.steps[2]!.status, activity: running.steps[2]!.activity, correlation: waiting[0]!.correlation }
    waiting[0]!.resolve({ header: {}, payload: { orderId: 7, status: 'Placed' } })
    const result = await running.done

    // Assert
    expect(whileWaiting).toEqual({ status: 'waiting', activity: 'Waiting for a message about 7, up to 60 s', correlation: 7 })
    expect(result).toEqual({ status: 'succeeded', outputs: { status: 'Placed', id: 7 }, error: undefined })
    expect(log).toEqual(['open orderPlaced', 'login', 'placeOrder', 'receive orderPlaced', 'getOrder'])
    expect(calls.map((call) => [call.body, call.parameters])).toEqual([
      [{ user: 'ada' }, []],
      [undefined, [{ name: 'Authorization', in: 'header', value: 'Bearer t0k' }]],
      [undefined, [{ name: 'id', in: 'path', value: 7 }]],
    ])
  })

  it('keeps a record of what each step did', async () => {
    // Arrange
    const { channels, waiting } = channelsWith()
    const running = start([checkout], { answers, channels, inputs: { user: 'ada' } })

    // Act
    await vi.advanceTimersByTimeAsync(1500)
    waiting[0]!.resolve({ header: {}, payload: { status: 'Placed' } })
    await running.done

    // Assert
    expect(running.steps.map(({ path, workflowId, stepId, depth, kind, label, status, attempt }) => ({ path, workflowId, stepId, depth, kind, label, status, attempt }))).toEqual([
      { path: 'signIn', workflowId: 'main', stepId: 'signIn', depth: 0, kind: 'operation', label: 'POST /login', status: 'succeeded', attempt: 1 },
      { path: 'order', workflowId: 'main', stepId: 'order', depth: 0, kind: 'operation', label: 'POST /orders', status: 'succeeded', attempt: 1 },
      { path: 'placed', workflowId: 'main', stepId: 'placed', depth: 0, kind: 'channel', label: 'receive orderPlaced', status: 'succeeded', attempt: 1 },
      { path: 'check', workflowId: 'main', stepId: 'check', depth: 0, kind: 'operation', label: 'GET /orders/{id}', status: 'succeeded', attempt: 1 },
    ])
    expect(running.steps[1]).toMatchObject({ outputs: { id: 7 }, criteria: [{ condition: '$statusCode == 201', met: true }], exchange: { statusCode: 201 }, missing: [] })
    expect(running.steps[2]).toMatchObject({ durationMs: 1500, activity: undefined, exchange: { message: { payload: { status: 'Placed' } } } })
  })

  it('lists every step as pending before anything is called', async () => {
    // Arrange
    let seen: string[] = []
    const steps: StepRun[] = []
    const { channels } = channelsWith({ open: async () => void (seen = steps.map((step) => step.status)) })

    // Act
    await run([checkout], { steps, channels, http: httpWith({ login: answer(500) }) })

    // Assert
    expect(seen).toEqual(['pending', 'pending', 'pending', 'pending'])
  })

  it('sends a message, with its header parameters', async () => {
    // Arrange
    const { channels } = channelsWith()
    const send = workflow([
      {
        stepId: 'reserve',
        operationId: 'reserve',
        parameters: [{ name: 'trace', in: 'header', value: 5 }],
        requestBody: { payload: { sku: '$inputs.sku' } },
        outputs: { sku: '$message.payload#/sku', trace: '$message.header.trace' },
      },
    ])

    // Act
    const { result, steps } = await run([send], { channels, inputs: { sku: 'A' } })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(vi.mocked(channels.send).mock.calls[0]![2]).toEqual({ header: { trace: '5' }, payload: { sku: 'A' } })
    expect(steps[0]).toMatchObject({ label: 'send stock', outputs: { sku: 'A', trace: '5' } })
    // Nothing is received, so nothing is listened to.
    expect(log).toEqual(['send stock'])
  })

  it('takes what a step does on a channel from the step itself', async () => {
    // Arrange
    const channelPath = '{$sourceDescriptions.events.url}#/channels/stock'

    // Act
    const sent = await run([workflow([{ stepId: 's', channelPath, action: 'send', requestBody: { payload: 1 } }])])
    const neither = await run([workflow([{ stepId: 's', channelPath }])])

    // Assert
    expect(sent.result.status).toBe('succeeded')
    expect(neither.steps[0]).toMatchObject({ status: 'failed', error: 'The step says neither send nor receive' })
  })

  it('applies the parameters of the workflow and of components, unless the step has its own', async () => {
    // Arrange
    const document = documentOf(
      [
        workflow([{ stepId: 'a', operationId: 'a', parameters: [{ name: 'page', in: 'query', value: 2 }, { reference: '$components.parameters.trace', value: 'own' }] }], {
          parameters: [{ name: 'page', in: 'query', value: 1 }, { name: 'lang', in: 'header', value: 'en' }],
        }),
      ],
      { parameters: { trace: { name: 'trace', in: 'header', value: 'shared' } } },
    )

    // Act
    await run(document.workflows!, { document })

    // Assert
    expect(calls[0]!.parameters).toEqual([
      { name: 'page', in: 'query', value: 2 },
      { name: 'lang', in: 'header', value: 'en' },
      { name: 'trace', in: 'header', value: 'own' },
    ])
  })

  it('runs steps after the ones they depend on', async () => {
    // Arrange
    const steps: ArazzoStep[] = [{ stepId: 'last', operationId: 'c', dependsOn: ['first'] }, { stepId: 'first', operationId: 'a' }]

    // Act
    const { steps: records } = await run([workflow(steps)])

    // Assert
    expect(log).toEqual(['a', 'c'])
    expect(records.map((record) => record.path)).toEqual(['first', 'last'])
  })

  it('collects the expressions without a value, on the step that uses them', async () => {
    // Act
    const { steps } = await run([
      workflow([{ stepId: 'a', operationId: 'a', parameters: [{ name: 'q', in: 'query', value: '$inputs.gone' }], outputs: { x: '$response.body#/gone', y: '$inputs.gone' } }]),
    ])

    // Assert
    expect(steps[0]).toMatchObject({ status: 'succeeded', missing: ['$inputs.gone', '$response.body#/gone'] })
  })

  it('reads steps and workflows named like members of the object prototype', async () => {
    // Arrange
    const steps: ArazzoStep[] = [
      { stepId: '__proto__', operationId: 'a', outputs: { v: '$statusCode' } },
      { stepId: 'constructor', operationId: 'b', outputs: { v: '$statusCode' } },
    ]

    // Act
    const { result } = await run([workflow(steps, { outputs: { first: '$steps.__proto__.outputs.v', second: '$steps.constructor.outputs.v' } })])

    // Assert
    expect(result.outputs).toEqual({ first: 200, second: 200 })
  })
})

describe('runWorkflow: what stops it before it starts', () => {
  const receiveThenCall = workflow([{ stepId: 'call', operationId: 'a' }, { stepId: 'wait', operationId: 'onOrderPlaced' }, { stepId: 'after', operationId: 'b' }])

  it('fails the step that receives from a channel it cannot listen to', async () => {
    // Arrange
    const { channels } = channelsWith({ open: async () => Promise.reject(new Error('No broker bridge')) })

    // Act
    const { result, steps } = await run([receiveThenCall], { channels })

    // Assert
    expect(result).toMatchObject({ status: 'failed', error: 'Step wait failed: No broker bridge' })
    expect(log).toEqual(['a'])
    expect(statuses(steps)).toEqual({ call: 'succeeded', wait: 'failed', after: 'skipped' })
    expect(steps[1]!.error).toBe('No broker bridge')
  })

  it('listens to each operation of a hub before the first step, and to a channel of a broker once', async () => {
    // Arrange
    const { channels } = channelsWith({
      open: async (target) => void log.push(`open ${target.operationName ?? target.channelName}`),
      receive: async (target) => (log.push(`receive ${target.operationName}`), { header: {}, payload: {} }),
    })
    const receive = (operationId: string, stepId = operationId): ArazzoStep => ({ stepId, operationId })

    // Act
    await run([workflow([{ stepId: 'call', operationId: 'a' }, receive('said'), receive('left'), receive('said', 'again'), receive('onStock'), receive('onStock', 'more')])], { channels })

    // Assert
    expect(log).toEqual(['open said', 'open left', 'open onStock', 'a', 'receive said', 'receive left', 'receive said', 'receive onStock', 'receive onStock'])
  })

  it('opens a channel again for the step that receives from it, also when that is retried', async () => {
    // Arrange: refused before the first step and the first time the step needs it, and let in after that.
    let refusals = 2
    const { channels } = channelsWith({
      open: async () => {
        log.push('open')
        if (refusals-- > 0) {
          throw new Error('Status code 401')
        }
      },
      receive: async () => (log.push('receive'), { header: {}, payload: {} }),
    })
    const wait: ArazzoStep = { stepId: 'wait', operationId: 'said', onFailure: [{ name: 'again', type: 'retry', retryLimit: 1 }] as ArazzoStep['onFailure'] }

    // Act
    const { result, steps } = await run([workflow([{ stepId: 'call', operationId: 'a' }, wait, { ...wait, stepId: 'more' }])], { channels })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(steps[1]!.attempt).toBe(2)
    expect(log).toEqual(['open', 'a', 'open', 'open', 'receive', 'receive'])
  })

  it("does the opposite of the hub for a step that only names one of a hub's operations", async () => {
    // Arrange
    const { channels } = channelsWith({ receive: async () => (log.push('receive chat'), { header: {}, payload: 'hi' }) })

    // Act
    const { result, steps } = await run([workflow([{ stepId: 'say', operationId: 'say' }, { stepId: 'hear', operationId: 'said' }])], { channels })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(log).toEqual(['open chat', 'send chat', 'receive chat'])
    expect(steps.map((step) => step.label)).toEqual(['send chat', 'receive chat'])
  })

  it.each(['reserve', 'onStock'])('waits to see the message of an observed step, and sends or takes nothing (%s)', async (operationId) => {
    // Arrange
    const receive = vi.fn(async () => ({ header: {}, payload: { sku: 'A' } }))
    const { channels } = channelsWith({ receive })
    const observed = { stepId: 'seen', operationId, 'x-observe': true, outputs: { sku: '$message.payload#/sku' } } as ArazzoStep

    // Act
    const { result, steps } = await run([workflow([observed, { stepId: 'taken', operationId: 'onStock' }])], { channels })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(log).toEqual(['open stock'])
    expect((receive.mock.calls as unknown[][]).map((call) => call[4] instanceof Set)).toEqual([true, false])
    expect(steps[0]).toMatchObject({ label: 'observe stock', outputs: { sku: 'A' } })
  })

  it('sees another message when an observed step is retried, and the same one as another step', async () => {
    // Arrange
    const messages = ['pending', 'ready'].map((state) => ({ header: {}, payload: { state } }))
    const receive: ChannelTransport['receive'] = async (_target, _root, _correlation, _signal, seen) => {
      const message = messages.find((candidate) => !seen!.has(candidate))!
      seen!.add(message)
      return message
    }
    const { channels } = channelsWith({ receive })
    const observe = (stepId: string, more: Partial<ArazzoStep> = {}) => ({ stepId, operationId: 'reserve', 'x-observe': true, outputs: { state: '$message.payload#/state' }, ...more }) as ArazzoStep
    const ready = observe('ready', { successCriteria: [{ condition: "$message.payload#/state == 'ready'" }], onFailure: [{ name: 'again', type: 'retry', retryLimit: 1 }] as ArazzoStep['onFailure'] })

    // Act
    const { result, steps } = await run([workflow([ready, observe('other')])], { channels })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(steps.map((step) => [step.attempt, step.outputs])).toEqual([[2, { state: 'ready' }], [1, { state: 'pending' }]])
  })

  it('needs no values for the message of an observed step', async () => {
    // Arrange
    const { channels } = channelsWith({ receive: async () => ({ header: {}, payload: {} }) })
    const observed = { stepId: 'seen', operationId: 'reserve', 'x-observe': true, requestBody: { payload: '$inputs.gone', replacements: [{ target: '/id', value: 1 }] } } as ArazzoStep

    // Act
    const { result, steps } = await run([workflow([observed])], { channels })

    // Assert
    expect(result.error).toBeUndefined()
    expect(steps[0]!.missing).toEqual([])
  })

  it('fails an observed step that makes a call, without making it', async () => {
    // Act
    const { result } = await run([workflow([{ stepId: 'call', operationId: 'a', 'x-observe': true } as ArazzoStep])])

    // Assert
    expect(result.error).toBe('Step call failed: Only a message on a channel can be observed, not a call')
    expect(log).toEqual([])
  })

  it.each([
    ['succeeds', answer(), 'succeeded'],
    ['fails', answer(500), 'failed'],
  ])('closes the channels once, after the last step, when the run %s', async (_, given, status) => {
    // Arrange
    const { channels } = channelsWith({ close: vi.fn(() => void log.push('close')) })

    // Act
    const { result } = await run([workflow([{ stepId: 'call', operationId: 'a' }])], { channels, answers: { a: given } })

    // Assert
    expect(result.status).toBe(status)
    expect(log).toEqual(['a', 'close'])
  })

  it('finishes without the channel when no step gets to receive from it', async () => {
    // Arrange
    const { channels } = channelsWith({ open: async () => Promise.reject(new Error('No broker bridge')) })
    const early = workflow([{ stepId: 'call', operationId: 'a', onSuccess: [{ name: 'done', type: 'end' }] }, { stepId: 'wait', operationId: 'onOrderPlaced' }])

    // Act
    const { result, steps } = await run([early], { channels })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(statuses(steps)).toEqual({ call: 'succeeded', wait: 'skipped' })
  })

  it('starts without a channel that takes too long to open, and finishes when no step receives from it', async () => {
    // Arrange
    const { channels } = channelsWith({ open: (_target, _root, signal) => aborted(signal) })
    const early = workflow([{ stepId: 'call', operationId: 'a', onSuccess: [{ name: 'done', type: 'end' }] }, { stepId: 'wait', operationId: 'onOrderPlaced' }])
    const { done } = start([early], { channels })

    // Act
    await vi.advanceTimersByTimeAsync(OPENING_LIMIT - 1)
    const before = [...log]
    await vi.advanceTimersByTimeAsync(1)

    // Assert
    expect(before).toEqual([])
    expect(log).toEqual(['a'])
    expect((await done).status).toBe('succeeded')
  })

  it('receives from a channel that opened late, and says when one never does', async () => {
    // Arrange
    const late = channelsWith({ open: () => new Promise((resolve) => setTimeout(resolve, OPENING_LIMIT + 2000)), receive: async () => ({ payload: {} }) })
    const never = channelsWith({ open: (_target, _root, signal) => aborted(signal) })
    const receive = workflow([{ stepId: 'wait', operationId: 'onOrderPlaced', timeout: 3000 }])

    // Act
    const [first, second] = [await run([receive], { channels: late.channels }), await run([receive], { channels: never.channels })]

    // Assert
    expect(first.result.status).toBe('succeeded')
    expect(second.steps[0]!.error).toBe('The broker bridge did not answer within 3 s')
  })

  it('lets the failure action of the step deal with a channel it cannot listen to', async () => {
    // Arrange
    const { channels } = channelsWith({ open: async () => Promise.reject(new Error('No broker bridge')) })
    const poll = workflow([{ stepId: 'wait', operationId: 'onOrderPlaced', onFailure: [{ name: 'poll', type: 'goto', stepId: 'ask' }] }, { stepId: 'ask', operationId: 'a' }])

    // Act
    const { result } = await run([poll], { channels })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(log).toEqual(['a'])
  })

  it('shows a channel of a nested workflow that cannot be listened to on its own step', async () => {
    // Arrange: the nested step shares its id with an unrelated one.
    const { channels } = channelsWith({ open: async () => Promise.reject(new Error('No broker bridge')) })
    const main = workflow([{ stepId: 'wait', operationId: 'a' }, { stepId: 'nested', workflowId: 'inner' }])
    const inner: ArazzoWorkflow = { workflowId: 'inner', steps: [{ stepId: 'wait', operationId: 'onOrderPlaced' }] }

    // Act
    const { steps } = await run([main, inner], { channels })

    // Assert
    expect(steps.map(({ path, status }) => [path, status])).toEqual([['wait', 'succeeded'], ['nested', 'failed'], ['nested/wait', 'failed']])
    expect(steps[2]!.error).toBe('No broker bridge')
  })

  it('opens the channels of every workflow it can reach', async () => {
    // Arrange
    const main = workflow([
      { stepId: 'a', operationId: 'a', onFailure: [{ name: 'recover', type: 'goto', workflowId: 'recovery' }] },
      { stepId: 'nested', workflowId: 'inner' },
    ])
    const inner: ArazzoWorkflow = { workflowId: 'inner', steps: [{ stepId: 'b', operationId: 'onOrderPlaced' }, { stepId: 'again', workflowId: 'main' }] }
    const recovery: ArazzoWorkflow = { workflowId: 'recovery', steps: [{ stepId: 'c', operationId: 'onStock' }] }
    const running = start([main, inner, recovery])

    // Act
    await vi.advanceTimersByTimeAsync(0)
    const opened = log.filter((entry) => entry.startsWith('open')).sort()
    running.controller.abort(new Error('done'))
    await running.done

    // Assert
    expect(opened).toEqual(['open orderPlaced', 'open stock'])
    expect(log.findIndex((entry) => entry === 'a')).toBe(2)
  })

  it('stops listening when it ends', async () => {
    // Arrange
    let listening: AbortSignal | undefined
    const { channels } = channelsWith({ open: async (_target, _root, signal) => void (listening = signal) })

    // Act
    await run([receiveThenCall], { channels, answers: { a: answer(500) } })

    // Assert
    expect(listening!.aborted).toBe(true)
  })

  it.each([
    ['an unknown workflow', { workflowId: 'gone' }, [workflow([])], 'Workflow gone was not found'],
    ['one that depends on an unknown workflow', {}, [workflow([{ stepId: 'a', operationId: 'a' }], { dependsOn: ['setup'] })], 'Workflow main depends on setup, which was not found'],
    [
      'one whose dependency depends on an unknown workflow',
      {},
      [workflow([{ stepId: 'a', operationId: 'a' }], { dependsOn: ['first', 'second'] }), { workflowId: 'first', steps: [{ stepId: 'b', operationId: 'b' }] }, { workflowId: 'second', dependsOn: ['gone'], steps: [] }],
      'Workflow second depends on gone, which was not found',
    ],
    [
      'workflows that depend on each other',
      {},
      [workflow([{ stepId: 'a', operationId: 'a' }], { dependsOn: ['other'] }), { workflowId: 'other', dependsOn: ['main'], steps: [{ stepId: 'b', operationId: 'b' }] }],
      'Workflow other depends on main, which cannot finish before it',
    ],
  ])('fails for %s', async (_, options, workflows, message) => {
    // Act
    const { result } = await run(workflows, options)

    // Assert
    expect(result.status).toBe('failed')
    expect(result.error).toContain(message)
    expect(log).toEqual([])
  })
})

describe('runWorkflow: channels with parameters in their address', () => {
  const channel = { address: 'jobs.{id}', parameters: { id: { location: '$message.payload#/job/id' } }, bindings: { kafka: {} } }
  const events = {
    asyncapi: '3.0.0',
    'x-scalar-original-source-url': 'https://docs.test/asyncapi.json',
    channels: { jobs: channel },
    operations: { onJob: { action: 'receive', channel: { $ref: '#/channels/jobs' } }, startJob: { action: 'send', channel: { $ref: '#/channels/jobs' } } },
  }
  const withJobs = { documents: { ...documents, events } }
  const byAddress = () =>
    channelsWith({
      open: vi.fn(async (target) => void log.push(`open ${target.channel!.address}`)),
      send: vi.fn(async (target) => void log.push(`send ${target.channel!.address}`)),
      receive: vi.fn(async (target) => (log.push(`receive ${target.channel!.address}`), { header: {}, payload: {} })),
    }).channels
  const receive = (value: string): ArazzoStep => ({ stepId: 'wait', operationId: 'onJob', parameters: [{ name: 'id', in: 'path', value }] })

  it('open as soon as the address is known, before the step that may have the message sent', async () => {
    // Arrange
    const create = { stepId: 'create', operationId: 'a', outputs: { id: '$response.body#/id' } }

    // Act
    const { result } = await run([workflow([create, { stepId: 'begin', operationId: 'b' }, receive('$steps.create.outputs.id')])], { ...withJobs, channels: byAddress(), answers: { a: answer(200, { id: 7 }) } })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(log).toEqual(['a', 'open jobs.7', 'b', 'receive jobs.7'])
  })

  it('open before the first step when the inputs say it, and again for another address', async () => {
    // Arrange: goes around twice, with the id the call returns each time.
    const again = { name: 'again', type: 'goto', stepId: 'next', criteria: [{ condition: '$steps.next.outputs.id == 1' }] }
    const loop = workflow([{ ...receive('$inputs.id'), stepId: 'first' }, { stepId: 'next', operationId: 'a', outputs: { id: '$response.body#/id' } }, { ...receive('$steps.next.outputs.id'), onSuccess: [again] as ArazzoStep['onSuccess'] }])

    // Act
    const { result } = await run([loop], { ...withJobs, inputs: { id: 0 }, channels: byAddress(), answers: { a: [answer(200, { id: 1 }), answer(200, { id: 2 })] } })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(log).toEqual(['open jobs.0', 'receive jobs.0', 'a', 'open jobs.1', 'receive jobs.1', 'a', 'open jobs.2', 'receive jobs.2'])
  })

  it('are the ones a step names, over its workflow, whether either says `path` or not', async () => {
    // Arrange
    const shared = (location?: 'path') => ({ parameters: [{ name: 'id', in: location, value: 'shared' }] })
    const own = (location?: 'path'): ArazzoStep => ({ stepId: 'wait', operationId: 'onJob', parameters: [{ name: 'id', in: location, value: 'own' }] })

    // Act
    await run([workflow([own('path')], shared())], { ...withJobs, channels: byAddress() })
    await run([workflow([own()], shared('path'))], { ...withJobs, channels: byAddress() })

    // Assert
    expect(log).toEqual(['open jobs.own', 'receive jobs.own', 'open jobs.own', 'receive jobs.own'])
  })

  it('only fail the step whose parameter cannot be evaluated, when the run gets there', async () => {
    // Arrange
    const invalid = { ...receive(''), parameters: [{ name: 'id', in: 'path', value: { context: '$inputs', selector: '$[', type: 'jsonpath' } }] } as ArazzoStep
    const first = { stepId: 'begin', operationId: 'a' }

    // Act
    const ended = await run([workflow([{ ...first, onSuccess: [{ name: 'done', type: 'end' }] }, invalid])], { ...withJobs, channels: byAddress() })
    const reached = await run([workflow([first, invalid])], { ...withJobs, channels: byAddress() })

    // Assert
    expect(ended.result.status).toBe('succeeded')
    expect(statuses(ended.steps)).toEqual({ begin: 'succeeded', wait: 'skipped' })
    expect(statuses(reached.steps)).toEqual({ begin: 'succeeded', wait: 'failed' })
    expect(log).toEqual(['a', 'a'])
  })

  it('are sent to where the message itself says', async () => {
    // Act
    await run([workflow([{ stepId: 'begin', operationId: 'startJob', requestBody: { payload: { job: { id: 'x' } } } }])], { ...withJobs, channels: byAddress() })

    // Assert
    expect(log).toEqual(['send jobs.x'])
  })
})

describe('runWorkflow: hubs with parameters in their address', () => {
  const hubWith = (channel: AnyRecord) => ({
    ...documents,
    hub: {
      asyncapi: '3.0.0',
      'x-scalar-original-source-url': 'https://docs.test/hub.json',
      channels: { room: { parameters: { id: { default: 'lobby' } }, ...channel } },
      operations: { said: { action: 'send', channel: { $ref: '#/channels/room' } } },
    },
  })
  const wait = (value: string): ArazzoStep => ({ stepId: 'wait', operationId: 'said', parameters: [{ name: 'id', value }] })
  const channelsAt = () =>
    channelsWith({
      open: async (target, root) => void log.push(`open ${addressOf(target, root)!.replace(/^\//, '')}`),
      receive: async () => ({ header: {}, payload: 'hello' }),
    }).channels

  it.each([
    ['address', { address: 'rooms/{id}', bindings: { 'x-signalr': {} } }],
    ['binding', { address: 'chat', bindings: { 'x-signalr': { hub: '/rooms/{id}' } } }],
  ])('waits for a value from an earlier step, rather than opening the placeholder or the default (%s)', async (_, channel) => {
    // Arrange
    const create: ArazzoStep = { stepId: 'create', operationId: 'placeOrder', outputs: { id: '$response.body#/id' } }

    // Act
    const { result } = await run([workflow([create, wait('$steps.create.outputs.id')])], { documents: hubWith(channel), channels: channelsAt(), answers: { placeOrder: answer(200, { id: 'Room 7' }) } })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(log).toEqual(['placeOrder', 'open rooms/Room%207'])
  })

  describe('in a workflow that is run later', () => {
    const create: ArazzoStep = { stepId: 'create', operationId: 'placeOrder', outputs: { id: '$response.body#/id' } }
    const child = (value?: string): ArazzoWorkflow => ({ workflowId: 'child', steps: [value === undefined ? { stepId: 'wait', operationId: 'said' } : wait(value)] })
    const invoke = (value?: string): ArazzoStep => ({ stepId: 'read', workflowId: 'child', ...(value === undefined ? {} : { parameters: [{ name: 'room', value }] }) })
    const goto = (value: string): ArazzoStep => ({ ...create, onSuccess: [{ name: 'on', type: 'goto', workflowId: 'child', parameters: [{ name: 'room', value }] }] })

    it.each<[string, ArazzoStep[], ArazzoWorkflow, string[]]>([
      ['a value of its own', [create, invoke()], child('blue'), ['open rooms/blue', 'placeOrder']],
      ['the default', [create, invoke()], child(), ['open rooms/lobby', 'placeOrder']],
      ['an input it is given', [create, invoke('$inputs.room')], child('$inputs.room'), ['open rooms/green', 'placeOrder']],
      ['an input a goto gives it', [goto('$inputs.room')], child('$inputs.room'), ['open rooms/green', 'placeOrder']],
      ['an input that is still to come, not the default', [create, invoke('$steps.create.outputs.id')], child('$inputs.room'), ['placeOrder', 'open rooms/7']],
    ])('are opened as soon as their address is known: %s', async (_, steps, later, expected) => {
      // Act
      const { result } = await run([workflow(steps), later], { inputs: { room: 'green' }, documents: hubWith({ address: 'rooms/{id}', bindings: { 'x-signalr': {} } }), channels: channelsAt(), answers: { placeOrder: answer(200, { id: 7 }) } })

      // Assert
      expect(result.status).toBe('succeeded')
      expect(log).toEqual(expected)
    })

    it.each<[string, string[], string[]]>([
      ['with its defaults', [], ['open rooms/blue', 'placeOrder']],
      ['not when the reader is asked first, who may change them', ['code'], ['placeOrder', 'open rooms/red']],
    ])('are opened for a workflow another depends on %s', async (_, required, expected) => {
      // Arrange
      const main = workflow([{ stepId: 'end', operationId: 'a' }], { dependsOn: ['submit', 'read'] })
      const submit: ArazzoWorkflow = { workflowId: 'submit', steps: [create] }
      const read = { workflowId: 'read', inputs: { type: 'object', required, properties: { room: { type: 'string', default: 'blue' }, code: { type: 'string' } } }, steps: [wait('$inputs.room')] } as ArazzoWorkflow

      // Act
      const { result } = await run([main, submit, read], { documents: hubWith({ address: 'rooms/{id}', bindings: { 'x-signalr': {} } }), channels: channelsAt(), ask: async () => ({ room: 'red', code: '1' }) })

      // Assert
      expect(result.status).toBe('succeeded')
      expect(log).toEqual([...expected, 'a'])
    })

    describe('and has its address from one it depends on', () => {
      const hub = { documents: hubWith({ address: 'rooms/{id}', bindings: { 'x-signalr': {} } }) }
      const setup: ArazzoWorkflow = { workflowId: 'setup', steps: [{ stepId: 'allocate', operationId: 'a', outputs: { room: '$response.body#/room' } }], outputs: { room: '$steps.allocate.outputs.room' } }
      const read: ArazzoWorkflow = { workflowId: 'child', dependsOn: ['setup'], steps: [wait('$workflows.setup.outputs.room')] }
      const submit: ArazzoWorkflow = { workflowId: 'submit', steps: [create] }

      it.each<[string, ArazzoWorkflow[]]>([
        ['its parent depends on too', [workflow([create, invoke()], { dependsOn: ['setup'] }), read]],
        ['its parent ran as a step', [workflow([{ stepId: 'first', workflowId: 'setup' }, create, invoke()]), read]],
        ['the one that goes to it depends on', [workflow([{ ...create, onSuccess: [{ name: 'on', type: 'goto', workflowId: 'child' }] }], { dependsOn: ['setup'] }), read]],
        ['another one it waits for ran', [{ ...read, workflowId: 'main', dependsOn: ['early', 'submit', 'setup'] }, submit, { workflowId: 'early', dependsOn: ['setup'], steps: [{ stepId: 'x', operationId: 'c' }] }]],
      ])('are opened once that ran, before the message is sent: %s', async (_, workflows) => {
        // Act
        const { result } = await run([...workflows, setup], { ...hub, channels: channelsAt(), answers: { a: answer(200, { room: 'blue' }) } })

        // Assert
        expect(result.status).toBe('succeeded')
        expect(log.filter((entry) => entry !== 'c')).toEqual(['a', 'open rooms/blue', 'placeOrder'])
      })

      describe('when another document has one of the same id', () => {
        const foreign = '$sourceDescriptions.other.setup'
        const url = 'https://docs.test/other.json'
        const other = { arazzo: '1.1.0', 'x-scalar-original-source-url': url, sourceDescriptions: [{ name: 'api', url: 'https://docs.test/openapi.json', type: 'openapi' }], workflows: [{ ...setup, steps: [{ ...setup.steps![0]!, operationId: 'b' }] }] }
        const early: ArazzoWorkflow = { workflowId: 'early', dependsOn: ['setup'], steps: [{ stepId: 'x', operationId: 'c' }] }

        it.each<[string, ArazzoWorkflow[]]>([
          ['run later, the other first', [workflow([create, invoke()], { dependsOn: [foreign, 'setup'] }), { ...read, dependsOn: [foreign, 'setup'] }]],
          ['run later, its own first', [workflow([create, invoke()], { dependsOn: [foreign, 'setup'] }), { ...read, dependsOn: ['setup', foreign] }]],
          ['under way, the other first', [{ ...read, workflowId: 'main', dependsOn: [foreign, 'early', 'submit', 'setup'] }, early, submit]],
          ['under way, its own first', [{ ...read, workflowId: 'main', dependsOn: ['early', 'setup', foreign, 'submit'] }, early, submit]],
        ])('are opened with what that of its own document gave: %s', async (_, workflows) => {
          // Arrange
          const document = documentOf([...workflows, setup])
          document.sourceDescriptions!.push({ name: 'other', url, type: 'arazzo' })

          // Act
          const { result } = await run([...workflows, setup], { document, documents: { ...hub.documents, other }, channels: channelsAt(), answers: { a: answer(200, { room: 'blue' }), b: answer(200, { room: 'red' }) } })

          // Assert
          expect(result.status).toBe('succeeded')
          expect(log.filter((entry) => entry.startsWith('open') || entry === 'placeOrder').at(-1)).toBe('placeOrder')
          expect(log).toContain('open rooms/blue')
        })
      })

      it('are not opened with what it gives when it runs again elsewhere', async () => {
        // Arrange
        const main = workflow([{ stepId: 'other', workflowId: 'child' }, create, wait('$workflows.setup.outputs.room')], { dependsOn: ['setup'] })
        const again: ArazzoWorkflow = { workflowId: 'child', steps: [{ stepId: 'again', workflowId: 'setup' }] }

        // Act
        const { result } = await run([main, again, setup], { ...hub, channels: channelsAt(), answers: { a: [answer(200, { room: 'blue' }), answer(200, { room: 'red' })] } })

        // Assert
        expect(result.status).toBe('succeeded')
        expect(log).toEqual(['a', 'open rooms/blue', 'a', 'placeOrder'])
      })
    })

    it('are found when the workflows invoke each other', async () => {
      // Arrange
      const loop: ArazzoWorkflow = { workflowId: 'child', steps: [{ ...wait('blue'), onFailure: [{ name: 'again', type: 'goto', workflowId: 'main', parameters: [{ name: 'room', value: '{$inputs.room}x' }] }] }] }

      // Act
      const { result } = await run([workflow([create, invoke('$inputs.room')]), loop], { inputs: { room: 'green' }, documents: hubWith({ address: 'rooms/{id}', bindings: { 'x-signalr': {} } }), channels: channelsAt() })

      // Assert
      expect(result.status).toBe('succeeded')
      expect(log).toEqual(['open rooms/blue', 'placeOrder'])
    })
  })

  it.each([
    ['its inputs say', '$inputs.room', ['open rooms/blue', 'a', 'b']],
    ['one of them gave', '$workflows.first.outputs.room', ['a', 'open rooms/red', 'b']],
  ])('opens the one %s before the workflows it depends on have the message sent', async (_, value, expected) => {
    // Arrange
    const main = workflow([wait(value)], { dependsOn: ['first', 'second'] })
    const first: ArazzoWorkflow = { workflowId: 'first', steps: [{ stepId: 's', operationId: 'a', outputs: { room: '$response.body#/room' } }], outputs: { room: '$steps.s.outputs.room' } }
    const second: ArazzoWorkflow = { workflowId: 'second', steps: [{ stepId: 's', operationId: 'b' }] }

    // Act
    const { result } = await run([main, first, second], { inputs: { room: 'blue' }, documents: hubWith({ address: 'rooms/{id}', bindings: { 'x-signalr': {} } }), channels: channelsAt(), answers: { a: answer(200, { room: 'red' }) } })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(log).toEqual(expected)
  })
})

describe('runWorkflow: failure', () => {
  const three = (second: Partial<ArazzoStep>, details: Partial<ArazzoWorkflow> = {}) =>
    workflow([{ stepId: 'first', operationId: 'a' }, { stepId: 'second', operationId: 'b', ...second }, { stepId: 'third', operationId: 'c' }], details)

  it('stops at the step that fails, and skips the rest', async () => {
    // Act
    const { result, steps } = await run([three({}, { outputs: { x: '$steps.third.outputs.y' } })], { answers: { b: answer(503) } })

    // Assert
    expect(result).toEqual({ status: 'failed', outputs: { x: undefined }, error: 'Step second failed: HTTP 503' })
    expect(statuses(steps)).toEqual({ first: 'succeeded', second: 'failed', third: 'skipped' })
    expect(steps[1]).toMatchObject({ error: 'HTTP 503', exchange: { statusCode: 503 } })
    expect(log).toEqual(['a', 'b'])
  })

  it('goes by the success criteria when there are any, whatever the status', async () => {
    // Act
    const met = await run([three({ successCriteria: [{ condition: '$statusCode == 404' }] })], { answers: { b: answer(404) } })
    const unmet = await run([three({ successCriteria: [{ condition: '$statusCode == 200' }, { condition: '$response.body.ok == true' }] })], { answers: { b: answer(200, { ok: false }) } })

    // Assert
    expect(met.result.status).toBe('succeeded')
    expect(unmet.steps[1]).toMatchObject({ status: 'failed', error: '200: $response.body.ok == true does not hold', criteria: [{ met: true }, { met: false }] })
  })

  it('fails the step when the call does', async () => {
    // Act
    const { steps } = await run([three({})], { answers: { b: async () => Promise.reject(new Error('No response')) } })

    // Assert
    expect(steps[1]).toMatchObject({ status: 'failed', error: 'No response' })
  })

  it('fails a step whose target is not there', async () => {
    // Act
    const { result, steps } = await run([workflow([{ stepId: 'x', operationId: 'gone' }])])

    // Assert
    expect(result.status).toBe('failed')
    expect(steps[0]!.error).toBe('gone was not found in the loaded documents')
  })

  it.each([
    ['has no value', '$steps.first.outputs.gone'],
    ['is null', '$inputs.nothing'],
    ['is empty', '$inputs.empty'],
  ])('fails a receive step whose correlation id %s, rather than take any message', async (_, correlationId) => {
    // Arrange
    const { channels } = channelsWith()

    // Act
    const { steps } = await run([three({ operationId: 'onOrderPlaced', correlationId })], { channels, inputs: { nothing: null, empty: '' } })

    // Assert
    expect(steps[1]).toMatchObject({ status: 'failed', error: `The correlation id ${correlationId} has no value, so no message can be matched` })
    expect(channels.receive).not.toHaveBeenCalled()
  })
})

describe('runWorkflow: actions', () => {
  it('ends early on success, as an end action says', async () => {
    // Act
    const { result, steps } = await run([
      workflow([{ stepId: 'a', operationId: 'a', outputs: { v: '$statusCode' }, onSuccess: [{ name: 'done', type: 'end' }] }, { stepId: 'b', operationId: 'b' }], { outputs: { v: '$steps.a.outputs.v' } }),
    ])

    // Assert
    expect(result).toEqual({ status: 'succeeded', outputs: { v: 200 }, error: undefined })
    expect(statuses(steps)).toEqual({ a: 'succeeded', b: 'skipped' })
    expect(steps[0]!.action).toBe('done (end)')
  })

  it('takes the first success action whose criteria hold, the workflow’s after the step’s', async () => {
    // Arrange
    const steps: ArazzoStep[] = [
      { stepId: 'a', operationId: 'a', onSuccess: [{ name: 'no', type: 'end', criteria: [{ condition: '$statusCode == 500' }] }] },
      { stepId: 'b', operationId: 'b' },
      { stepId: 'c', operationId: 'c', onSuccess: [{ name: 'skip', type: 'end' }] },
    ]

    // Act
    const { steps: records } = await run([workflow(steps, { successActions: [{ name: 'skip', type: 'goto', stepId: 'c', criteria: [{ condition: '$statusCode == 200' }] }] })])

    // Assert
    expect(log).toEqual(['a', 'c'])
    expect(records.map((record) => record.action)).toEqual(['skip (goto)', undefined, 'skip (end)'])
  })

  it('goes back to a step until its criteria no longer say so', async () => {
    // Arrange
    const pending = answer(200, { status: 'pending' })
    const poll = workflow([
      { stepId: 'a', operationId: 'a' },
      { stepId: 'b', operationId: 'b', onSuccess: [{ name: 'again', type: 'goto', stepId: 'a', criteria: [{ condition: "$response.body#/status == 'pending'" }] }] },
    ])

    // Act
    const { result, steps } = await run([poll], { answers: { b: [pending, pending, answer(200, { status: 'done' })] } })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(log).toEqual(['a', 'b', 'a', 'b', 'a', 'b'])
    expect(steps.map((step) => step.attempt)).toEqual([3, 3])
  })

  it('cuts off a goto that loops', async () => {
    // Act
    const { result, steps } = await run([workflow([{ stepId: 'a', operationId: 'a', onSuccess: [{ name: 'again', type: 'goto', stepId: 'a' }] }, { stepId: 'b', operationId: 'b' }])])

    // Assert
    expect(result.status).toBe('failed')
    expect(result.error).toContain('seems to loop')
    expect(log.length).toBeLessThanOrEqual(200)
    expect(statuses(steps)).toEqual({ a: 'failed', b: 'skipped' })
  })

  it('cuts off workflows that invoke each other', async () => {
    // Act
    const { result, steps } = await run([workflow([{ stepId: 'x', workflowId: 'other' }]), { workflowId: 'other', steps: [{ stepId: 'y', workflowId: 'main' }] }])

    // Assert
    expect(result.status).toBe('failed')
    expect(steps.filter((step) => LIVE.includes(step.status))).toEqual([])
  })

  it('fails on a goto to a step that is not there', async () => {
    // Act
    const success = await run([workflow([{ stepId: 'a', operationId: 'a', onSuccess: [{ name: 'on', type: 'goto', stepId: 'gone' }] }])])
    const failure = await run([workflow([{ stepId: 'a', operationId: 'a', onFailure: [{ name: 'on', type: 'goto', stepId: 'gone' }] }])], { answers: { a: answer(500) } })

    // Assert
    expect([success.result, failure.result]).toMatchObject(Array(2).fill({ status: 'failed', error: 'Action on goes to the unknown step gone' }))
  })

  it('recovers from a failure with a goto', async () => {
    // Act
    const { result, steps } = await run(
      [
        workflow([
          { stepId: 'a', operationId: 'a', onFailure: [{ name: 'recover', type: 'goto', stepId: 'c' }] },
          { stepId: 'b', operationId: 'b' },
          { stepId: 'c', operationId: 'c' },
        ]),
      ],
      { answers: { a: answer(500) } },
    )

    // Assert
    expect(result).toMatchObject({ status: 'succeeded', error: undefined })
    expect(statuses(steps)).toEqual({ a: 'failed', b: 'skipped', c: 'succeeded' })
    expect(steps[0]!.action).toBe('recover (goto)')
  })

  it('stays failed when the failure action is to end', async () => {
    // Act
    const { result, steps } = await run([workflow([{ stepId: 'a', operationId: 'a', onFailure: [{ name: 'stop', type: 'end' }] }, { stepId: 'b', operationId: 'b' }])], { answers: { a: answer(500) } })

    // Assert
    expect(result.status).toBe('failed')
    expect(steps[0]).toMatchObject({ status: 'failed', action: 'stop (end)' })
    expect(steps[1]!.status).toBe('skipped')
  })

  it('hands over to the workflow a goto names, with its parameters', async () => {
    // Arrange
    const main = workflow([
      { stepId: 'a', operationId: 'a', outputs: { id: '$response.body#/id' }, onSuccess: [{ name: 'on', type: 'goto', workflowId: 'next', parameters: [{ name: 'order', value: '$steps.a.outputs.id' }] }] },
      { stepId: 'b', operationId: 'b' },
    ])
    const next: ArazzoWorkflow = { workflowId: 'next', steps: [{ stepId: 'c', operationId: 'c' }], outputs: { order: '$inputs.order' } }

    // Act
    const { result, steps } = await run([main, next], { answers: { a: answer(200, { id: 5 }) } })

    // Assert
    expect(result).toMatchObject({ status: 'succeeded', outputs: { order: 5 } })
    expect(log).toEqual(['a', 'c'])
    expect(steps.map((step) => [step.workflowId, step.stepId, step.depth, step.status])).toEqual([
      ['main', 'a', 0, 'succeeded'],
      ['next', 'c', 1, 'succeeded'],
      ['main', 'b', 0, 'skipped'],
    ])
  })
})

describe('runWorkflow: retry', () => {
  const retrying = (action: AnyRecord = {}, ...others: AnyRecord[]) =>
    workflow([{ stepId: 'a', operationId: 'a', onFailure: [{ name: 'again', type: 'retry', ...action }, ...others] as ArazzoStep['onFailure'] }, { stepId: 'b', operationId: 'b' }])

  it('tries again after retryAfter, and carries on once the step succeeds', async () => {
    // Arrange
    const running = start([retrying({ retryAfter: 2, retryLimit: 3 })], { answers: { a: [answer(503), answer(503), answer(200)] } })

    // Act
    await vi.advanceTimersByTimeAsync(1999)
    const waiting = { ...running.steps[0]! }
    const callsBefore = log.length
    await vi.advanceTimersByTimeAsync(1)
    const callsAfter = log.length
    await vi.runAllTimersAsync()
    const result = await running.done

    // Assert
    expect(waiting).toMatchObject({ status: 'waiting', activity: 'Retry 1 of 3 in 2 s (again)', error: 'HTTP 503' })
    expect([callsBefore, callsAfter]).toEqual([1, 2])
    expect(result).toMatchObject({ status: 'succeeded', error: undefined })
    expect(running.steps[0]).toMatchObject({ status: 'succeeded', attempt: 3, error: undefined, activity: undefined })
    expect(log).toEqual(['a', 'a', 'a', 'b'])
  })

  it.each([
    [undefined, 2],
    [0, 1],
    [2, 3],
  ])('with a retryLimit of %s calls a failing step %i times', async (retryLimit, expected) => {
    // Act
    const { result, steps } = await run([retrying({ retryLimit })], { answers: { a: answer(500) } })

    // Assert
    expect(log).toHaveLength(expected)
    expect(result).toMatchObject({ status: 'failed', error: 'Step a failed: HTTP 500' })
    expect(statuses(steps)).toEqual({ a: 'failed', b: 'skipped' })
  })

  it('goes on to the next action once its retries are used up', async () => {
    // Act
    const { result, steps } = await run([retrying({ retryLimit: 2 }, { name: 'giveUp', type: 'goto', stepId: 'b' })], { answers: { a: answer(500) } })

    // Assert
    expect(log).toEqual(['a', 'a', 'a', 'b'])
    expect(result.status).toBe('succeeded')
    expect(steps[0]).toMatchObject({ status: 'failed', action: 'giveUp (goto)' })
  })

  it('does not retry when the criteria of the action do not hold', async () => {
    // Act
    await run([retrying({ retryLimit: 5, criteria: [{ condition: '$statusCode == 503' }] })], { answers: { a: [answer(503), answer(400)] } })

    // Assert
    expect(log).toEqual(['a', 'a'])
  })

  it.each([
    ['seconds', '5'],
    ['a date', 'Thu, 01 Jan 2026 12:00:05 GMT'],
  ])('waits as long as the server asks, in %s', async (_, header) => {
    // Arrange
    const running = start([retrying({ retryAfter: 1 })], { answers: { a: [answer(429, {}, { 'retry-after': header }), answer(200)] } })

    // Act
    await vi.advanceTimersByTimeAsync(4999)
    const before = log.length
    await vi.advanceTimersByTimeAsync(1)
    await running.done

    // Assert
    expect(before).toBe(1)
    expect(log).toEqual(['a', 'a', 'b'])
  })

  it.each(['soon', '-5', '', 'Thu, 01 Jan 2020 00:00:00 GMT'])('copes with a Retry-After of %j', async (header) => {
    // Act
    const { result } = await run([retrying({ retryAfter: 1 })], { answers: { a: [answer(429, {}, { 'retry-after': header }), answer(200)] } })

    // Assert
    expect(result.status).toBe('succeeded')
  })

  it('runs the step or workflow a retry names first, and the step can read what that workflow gave', async () => {
    // Arrange
    const steps: ArazzoStep[] = [
      { stepId: 'a', operationId: 'a' },
      { stepId: 'b', operationId: 'b', onFailure: [{ name: 'again', type: 'retry', stepId: 'a' }] },
      {
        stepId: 'c',
        operationId: 'c',
        parameters: [{ name: 'token', in: 'header', value: '$workflows.refresh.outputs.token' }],
        onFailure: [{ name: 'refresh', type: 'retry', workflowId: 'refresh' }],
      },
    ]
    const refresh: ArazzoWorkflow = { workflowId: 'refresh', steps: [{ stepId: 'login', operationId: 'login', outputs: { token: '$response.body#/token' } }], outputs: { token: '$steps.login.outputs.token' } }

    // Act
    const { result, steps: records } = await run([workflow(steps), refresh], { answers: { b: [answer(500), answer()], c: [answer(401), answer()], login: answer(200, { token: 'new' }) } })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(log).toEqual(['a', 'b', 'a', 'b', 'c', 'login', 'c'])
    expect(calls.at(-1)!.parameters).toEqual([{ name: 'token', in: 'header', value: 'new' }])
    expect(records.map((record) => [record.stepId, record.depth])).toEqual([['a', 0], ['b', 0], ['c', 0], ['login', 1]])
  })

  it.each<[string, AnyRecord, string[], string]>([
    ['the step it names fails', { stepId: 'a' }, ['a', 'b', 'a'], 'Step b was not retried, step a failed: HTTP 503'],
    ['the workflow it names fails', { workflowId: 'broken' }, ['a', 'b', 'c'], 'Step b was not retried, workflow broken failed: Step c failed: HTTP 500'],
    ['the workflow it names cannot start', { workflowId: 'blocked' }, ['a', 'b', 'c'], 'Step b was not retried, workflow blocked failed: Workflow blocked was not started, broken, which it depends on, failed: Step c failed: HTTP 500'],
    ['the step it names is unknown', { stepId: 'nowhere' }, ['a', 'b'], 'Action again retries after the unknown step nowhere'],
    ['the workflow it names is unknown', { workflowId: 'nowhere' }, ['a', 'b'], 'Action again retries after the unknown workflow nowhere'],
  ])('does not try again when %s', async (_, first, expected, error) => {
    // Arrange
    const main = workflow([{ stepId: 'a', operationId: 'a' }, { stepId: 'b', operationId: 'b', onFailure: [{ name: 'again', type: 'retry', retryLimit: 3, ...first }] as ArazzoStep['onFailure'] }])
    const broken: ArazzoWorkflow = { workflowId: 'broken', steps: [{ stepId: 'c', operationId: 'c' }] }
    const blocked: ArazzoWorkflow = { workflowId: 'blocked', dependsOn: ['broken'], steps: [{ stepId: 'login', operationId: 'login' }] }

    // Act
    const { result, steps } = await run([main, broken, blocked], { answers: { a: [answer(), answer(503)], b: answer(500), c: answer(500) } })

    // Assert
    expect(log).toEqual(expected)
    expect(result).toMatchObject({ status: 'failed', error })
    expect(steps.find((step) => step.path === 'b')).toMatchObject({ status: 'failed', activity: undefined })
  })

  it.each([
    ['tries again when the step it names chooses the same action', 'open', ['a', 'c', 'b', 'a', 'b']],
    ['follows the step it names when that chooses another action', 'closed', ['a', 'c', 'b', 'a']],
  ])('%s', async (_, state, expected) => {
    // Arrange: a step between the two, which a retry must not repeat.
    const main = workflow([
      { stepId: 'a', operationId: 'a', onSuccess: [{ name: 'closed', type: 'end', criteria: [{ condition: "$response.body#/state == 'closed'" }] }, { name: 'open', type: 'goto', stepId: 'c' }] },
      { stepId: 'c', operationId: 'c' },
      { stepId: 'b', operationId: 'b', onFailure: [{ name: 'again', type: 'retry', stepId: 'a' }] },
    ])

    // Act
    const { result } = await run([main], { answers: { a: [answer(200, { state: 'open' }), answer(200, { state })], b: [answer(500), answer()] } })

    // Assert
    expect(log).toEqual(expected)
    expect(result).toEqual({ status: 'succeeded', outputs: {}, error: undefined })
  })
})

describe('runWorkflow: nested workflows', () => {
  const inner: ArazzoWorkflow = {
    workflowId: 'inner',
    steps: [{ stepId: 'one', operationId: 'b', parameters: [{ name: 'q', in: 'query', value: '$inputs.sku' }], outputs: { id: '$response.body#/id' } }, { stepId: 'two', operationId: 'c' }],
    outputs: { id: '$steps.one.outputs.id' },
  }
  const main = workflow(
    [
      { stepId: 'before', operationId: 'a' },
      { stepId: 'nested', workflowId: 'inner', parameters: [{ name: 'sku', value: '$inputs.wanted' }], outputs: { order: '$outputs.id' } },
      { stepId: 'after', operationId: 'a', parameters: [{ name: 'id', in: 'query', value: '$steps.nested.outputs.order' }] },
    ],
    { outputs: { direct: '$workflows.inner.outputs.id', asked: '$workflows.inner.inputs.sku' } },
  )

  it('passes inputs in and outputs out, and lists the steps under the one invoking them', async () => {
    // Act
    const { result, steps } = await run([main, inner], { inputs: { wanted: 'A' }, answers: { b: answer(200, { id: 9 }) } })

    // Assert
    expect(result).toEqual({ status: 'succeeded', outputs: { direct: 9, asked: 'A' }, error: undefined })
    expect(calls.map((call) => call.parameters.map((parameter) => parameter.value))).toEqual([[], ['A'], [], [9]])
    expect(steps.map((step) => [step.path, step.workflowId, step.depth, step.label])).toEqual([
      ['before', 'main', 0, 'GET /a'],
      ['nested', 'main', 0, 'inner'],
      ['nested/one', 'inner', 1, 'GET /b'],
      ['nested/two', 'inner', 1, 'GET /c'],
      ['after', 'main', 0, 'GET /a'],
    ])
  })

  it('fails the step when the workflow fails, and skips the rest of both', async () => {
    // Act
    const { result, steps } = await run([main, inner], { answers: { b: answer(500) } })

    // Assert
    expect(result.error).toBe('Step nested failed: Step one failed: HTTP 500')
    expect(statuses(steps)).toEqual({ before: 'succeeded', nested: 'failed', 'nested/one': 'failed', 'nested/two': 'skipped', after: 'skipped' })
  })

  it('lists the steps of a workflow that runs again once', async () => {
    // Arrange
    const again = workflow([{ stepId: 'nested', workflowId: 'inner', onFailure: [{ name: 'again', type: 'retry' }] }])

    // Act
    const { result, steps } = await run([again, inner], { answers: { b: [answer(500), answer()] } })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(statuses(steps)).toEqual({ nested: 'succeeded', 'nested/one': 'succeeded', 'nested/two': 'succeeded' })
    expect(steps).toHaveLength(3)
  })

  describe('that depend on others', () => {
    const init: ArazzoWorkflow = { workflowId: 'init', steps: [{ stepId: 'login', operationId: 'login' }] }
    const child: ArazzoWorkflow = { workflowId: 'child', dependsOn: ['init'], steps: [{ stepId: 'b', operationId: 'b' }] }

    it('run it first, in the order it is listed, below the step that needs it', async () => {
      // Act
      const { result, steps } = await run([workflow([{ stepId: 'child', workflowId: 'child' }]), child, init])

      // Assert
      expect(log).toEqual(['login', 'b'])
      expect(result.status).toBe('succeeded')
      expect(steps.map((step) => [step.path, step.depth, step.status])).toEqual([
        ['child', 0, 'succeeded'],
        ['child/←init/login', 2, 'succeeded'],
        ['child/b', 1, 'succeeded'],
      ])
    })

    it('are not started when it fails, also when it failed before in this run', async () => {
      // Arrange
      const before = { stepId: 'init', workflowId: 'init', onFailure: [{ name: 'anyway', type: 'goto', stepId: 'child' }] }

      // Act
      const { result, steps } = await run([workflow([before, { stepId: 'child', workflowId: 'child' }]), child, init], { answers: { login: answer(500) } })

      // Assert
      expect(log).toEqual(['login', 'login'])
      expect(result.error).toBe('Step child failed: Workflow child was not started, init, which it depends on, failed: Step login failed: HTTP 500')
      expect(statuses(steps)).toMatchObject({ child: 'failed', 'child/←init/login': 'failed', 'child/b': 'skipped' })
    })

    it('run each once, those another depends on first, and give their inputs and outputs', async () => {
      // Arrange
      const main = workflow([{ stepId: 'a', operationId: 'a', parameters: [{ name: 'token', in: 'header', value: '$workflows.init.outputs.token' }, { name: 'who', in: 'query', value: '$workflows.init.inputs.who' }] }], { dependsOn: ['second', 'init'] })
      const second: ArazzoWorkflow = { workflowId: 'second', dependsOn: ['init'], steps: [{ stepId: 'b', operationId: 'b' }] }
      const first: ArazzoWorkflow = { ...init, inputs: { type: 'object', properties: { who: { type: 'string', default: 'Ada' } }, required: ['who'] }, outputs: { token: '$steps.login.outputs.token' }, steps: [{ stepId: 'login', operationId: 'login', outputs: { token: '$response.body#/token' } }] }

      // Act
      const { result, steps } = await run([main, second, first], { answers: { login: answer(200, { token: 't' }) } })

      // Assert
      expect(result.status).toBe('succeeded')
      expect(log).toEqual(['login', 'b', 'a'])
      expect(calls.at(-1)!.parameters.map((parameter) => parameter.value)).toEqual(['t', 'Ada'])
      expect(steps.map((step) => [step.path, step.depth])).toEqual([['←second/←init/login', 2], ['←second/b', 1], ['a', 0]])
    })

    it('fail when it is still going: one of its steps invokes them', async () => {
      // Act
      const { result } = await run([workflow([{ stepId: 'a', operationId: 'a' }, { stepId: 'child', workflowId: 'child' }]), { ...child, dependsOn: ['main'] }])

      // Assert
      expect(log).toEqual(['a'])
      expect(result.error).toBe('Step child failed: Workflow child depends on main, which cannot finish before it')
    })

    it('open the channels it receives from before the first step', async () => {
      // Act
      const { channels } = channelsWith({ receive: async () => ({ header: {}, payload: {} }) })
      await run([{ ...child, workflowId: 'main' }, { workflowId: 'init', steps: [{ stepId: 'login', operationId: 'login' }, { stepId: 'wait', operationId: 'onStock' }] }], { channels })

      // Assert
      expect(log).toEqual(['open stock', 'login', 'b'])
    })

    it.each([false, true])('does not repeat one that another handed over to, also when it hands over in turn: %s', async (chained) => {
      // Arrange
      const goto = (workflowId: string) => ({ onSuccess: [{ name: 'on', type: 'goto' as const, workflowId, parameters: [{ name: 'for', value: workflowId }] }] })
      const one = (workflowId: string, operationId: string, next?: string): ArazzoWorkflow => ({ workflowId, steps: [{ stepId: 's', operationId, ...(next ? goto(next) : {}) }] })
      const confirm: ArazzoWorkflow = { ...one('confirm', 'c'), outputs: { of: 'confirm' } }
      const main = workflow([{ stepId: 'last', operationId: 'login', parameters: [{ name: 'who', in: 'query', value: '$workflows.charge.inputs.for' }, { name: 'of', in: 'query', value: '$workflows.charge.outputs.of' }] }], { dependsOn: ['begin', 'charge'] })

      // Act
      const { result, steps } = await run([main, one('begin', 'a', 'charge'), one('charge', 'b', chained ? 'confirm' : undefined), confirm])

      // Assert
      expect(result.status).toBe('succeeded')
      expect(log).toEqual(chained ? ['a', 'b', 'c', 'login'] : ['a', 'b', 'login'])
      expect(steps.map((step) => step.status)).toEqual(log.map(() => 'succeeded'))
      expect(calls.at(-1)!.parameters.map(({ value }) => value)).toEqual(['charge', chained ? 'confirm' : undefined])
    })

    describe('and need inputs', () => {
      const inputs = { type: 'object', properties: { user: { type: 'string' }, tries: { type: 'integer', default: 3 }, code: { type: 'string' } }, required: ['user', 'tries', 'code'] }
      const asking: ArazzoWorkflow = {
        workflowId: 'init',
        inputs,
        steps: [{ stepId: 'login', operationId: 'login', parameters: [{ name: 'user', in: 'query', value: '$inputs.user' }], 'x-ask': { inputs: ['code'] } } as ArazzoStep],
      }

      it('ask the reader, never taking an input of the same name', async () => {
        // Arrange
        const ask = vi.fn(async (question: { schema: { properties?: AnyRecord } }) => (question.schema.properties!.code ? { code: '1' } : { user: 'Ada', tries: 3 }))

        // Act
        const { result } = await run([{ ...child, workflowId: 'main' }, asking], { inputs: { user: 'somebody else' }, ask })

        // Assert
        expect(result.status).toBe('succeeded')
        expect(ask.mock.calls.map(([question]) => question)).toMatchObject([
          { path: '←init/login', message: 'main depends on init, which runs first with these inputs.', suggest: { tries: 3 }, schema: { required: ['user', 'tries'] } },
          { path: '←init/login', schema: { required: ['code'] } },
        ])
        expect(calls[0]!.parameters).toEqual([{ name: 'user', in: 'query', value: 'Ada' }])
      })

      it('give the reader time beyond that of the step that invokes them', async () => {
        // Arrange
        const ask = async (): Promise<AnyRecord> => new Promise((resolve) => setTimeout(() => resolve({ user: 'Ada', code: '1' }), 60_000))

        // Act
        const { result } = await run([workflow([{ stepId: 'child', workflowId: 'child', timeout: 1000 }]), child, asking], { ask })

        // Assert
        expect(result.status).toBe('succeeded')
      })

      it('fail when nobody can be asked', async () => {
        // Act
        const { result, steps } = await run([{ ...child, workflowId: 'main' }, asking])

        // Assert
        expect(log).toEqual([])
        expect(result.error).toBe('Workflow main was not started, init, which it depends on, failed: it needs user, and nobody can be asked')
        expect(statuses(steps)).toEqual({ '←init/login': 'failed', b: 'skipped' })
      })

      it('do not make a retry see another answer than before', async () => {
        // Arrange: the answer is given in the dependency, which runs only the first time.
        const main = workflow([{ stepId: 'child', workflowId: 'child' }, { stepId: 'between', operationId: 'a' }, { stepId: 'c', operationId: 'c', onFailure: [{ name: 'again', type: 'retry', stepId: 'child' }] }])

        // Act
        const { result } = await run([main, child, asking], { ask: async ({ schema }) => (schema.properties!.code ? { code: '1' } : { user: 'Ada' }), answers: { c: [answer(500), answer()] } })

        // Assert: a changed answer would run the step between the two again.
        expect(log).toEqual(['login', 'b', 'a', 'c', 'b', 'c'])
        expect(result.status).toBe('succeeded')
      })
    })

    it('are checked once each, however many depend on the same one', async () => {
      // Arrange: each depends on the next two, which makes millions of ways through them.
      const names = Array.from({ length: 40 }, (_, index) => (index ? `w${index}` : 'main'))
      const workflows = names.map((workflowId, index): ArazzoWorkflow => ({ workflowId, dependsOn: names.slice(index + 1, index + 3), steps: [{ stepId: 'a', operationId: 'a' }] }))

      // Act
      const { result } = await run(workflows)

      // Assert
      expect(result.status).toBe('succeeded')
      expect(log).toHaveLength(names.length)
    }, 5000)

    it('keep showing what the other did when the step that invokes them is retried', async () => {
      // Arrange: the first attempt gets no further than the dependency's own dependency.
      const base: ArazzoWorkflow = { workflowId: 'base', steps: [{ stepId: 'c', operationId: 'c' }] }
      const retried = { stepId: 'child', workflowId: 'child', onFailure: [{ name: 'again', type: 'retry', retryLimit: 2 }] }

      // Act
      const { result, steps } = await run([workflow([retried]), child, { ...init, dependsOn: ['base'] }, base], { answers: { login: [answer(500), answer()], b: [answer(500), answer()] } })

      // Assert
      expect(result.status).toBe('succeeded')
      expect(log).toEqual(['c', 'login', 'login', 'b', 'b'])
      expect(steps.map((step) => [step.path, step.status])).toEqual([
        ['child', 'succeeded'],
        ['child/←init/←base/c', 'succeeded'],
        ['child/←init/login', 'succeeded'],
        ['child/b', 'succeeded'],
      ])
      expect(steps[1]!.exchange?.statusCode).toBe(200)
    })

    it.each([[['init', '$sourceDescriptions.other.init']], [['$sourceDescriptions.other.init', 'init']]])('read the one of their own document by its plain id: %j', async (dependsOn) => {
      // Arrange
      const giving = (value: string): ArazzoWorkflow => ({ ...init, outputs: { from: value } })
      const other = { ...documentOf([giving('other')]), 'x-scalar-original-source-url': 'https://docs.test/other.json' }
      const parameters = ['$workflows.init.outputs.from', '$sourceDescriptions.other.init.outputs.from', '$sourceDescriptions.other.url'].map((value, index) => ({ name: `p${index}`, in: 'query' as const, value }))
      const document = documentOf([workflow([{ stepId: 'a', operationId: 'a', parameters }], { dependsOn }), giving('own')])
      document.sourceDescriptions!.push({ name: 'other', url: 'https://docs.test/other.json', type: 'arazzo' })

      // Act
      await run(document.workflows!, { document, documents: { ...documents, other } })

      // Assert
      expect(calls.at(-1)!.parameters.map((parameter) => parameter.value)).toEqual(['own', 'other', 'https://docs.test/other.json'])
    })

    it('run once the other has succeeded in this run', async () => {
      // Act
      const { result } = await run([workflow([{ stepId: 'init', workflowId: 'init' }, { stepId: 'child', workflowId: 'child' }]), child, init])

      // Assert
      expect(log).toEqual(['login', 'b'])
      expect(result.status).toBe('succeeded')
    })
  })

  it('fails a step whose workflow is not loaded', async () => {
    // Act
    const { steps } = await run([workflow([{ stepId: 'x', workflowId: 'gone' }])])

    // Assert
    expect(steps[0]).toMatchObject({ status: 'failed', error: 'Workflow gone is not loaded' })
  })

  it('runs a workflow of another loaded document, whose targets resolve there', async () => {
    // Arrange
    const other = { ...documentOf([{ workflowId: 'remote', steps: [{ stepId: 'far', operationId: 'getOrder' }] }]), 'x-scalar-original-source-url': 'https://docs.test/other.json' }
    const document = documentOf([workflow([{ stepId: 'x', workflowId: '$sourceDescriptions.other.remote' }])])
    document.sourceDescriptions!.push({ name: 'other', url: 'https://docs.test/other.json', type: 'arazzo' })

    // Act
    const { result, steps } = await run(document.workflows!, { document, documents: { ...documents, other } })

    // Assert
    expect(result.status).toBe('succeeded')
    expect(statuses(steps)).toEqual({ x: 'succeeded', 'x/far': 'succeeded' })
  })
})

describe('runWorkflow: time', () => {
  it('fails a step that takes longer than its timeout', async () => {
    // Arrange
    const running = start([workflow([{ stepId: 'a', operationId: 'a', timeout: 1500 }])], { http: forever })

    // Act
    await vi.advanceTimersByTimeAsync(1499)
    const before = running.steps[0]!.status
    await vi.advanceTimersByTimeAsync(1)
    const result = await running.done

    // Assert
    expect(before).toBe('running')
    expect(result).toMatchObject({ status: 'failed', error: 'Step a failed: No answer within 1.5 s' })
    expect(running.steps[0]!.durationMs).toBe(1500)
  })

  it.each([
    [250, 250],
    [undefined, DEFAULT_RECEIVE_TIMEOUT],
  ])('waits for a message for a timeout of %s ms', async (timeout, expected) => {
    // Arrange
    const running = start([workflow([{ stepId: 'wait', operationId: 'onOrderPlaced', timeout, onFailure: [{ name: 'late', type: 'goto', stepId: 'after' }] }, { stepId: 'after', operationId: 'a' }])])

    // Act
    await vi.advanceTimersByTimeAsync(expected - 1)
    const before = running.steps[0]!.status
    await vi.advanceTimersByTimeAsync(1)
    const result = await running.done

    // Assert
    expect(before).toBe('waiting')
    expect(running.steps[0]).toMatchObject({ status: 'failed', error: `No matching message within ${expected / 1000} s` })
    expect(result.status).toBe('succeeded')
  })

  it('applies the timeout of a step to the workflow it invokes, and lets its actions deal with it', async () => {
    // Arrange
    const main = workflow([
      { stepId: 'nested', workflowId: 'inner', timeout: 1000, onFailure: [{ name: 'recover', type: 'goto', stepId: 'after' }] },
      { stepId: 'after', operationId: 'b' },
    ])
    const inner: ArazzoWorkflow = { workflowId: 'inner', steps: [{ stepId: 'slow', operationId: 'a' }, { stepId: 'never', operationId: 'c' }] }
    const running = start([main, inner], { answers: { a: forever } })

    // Act
    await vi.advanceTimersByTimeAsync(1000)
    const result = running.result()
    running.controller.abort(new Error('clean up'))
    await running.done

    // Assert
    expect(result).toMatchObject({ status: 'succeeded' })
    expect(running.steps[0]!.error).toBe('No answer within 1 s')
    expect(statuses(running.steps)).toEqual({ nested: 'failed', 'nested/slow': 'failed', 'nested/never': 'skipped', after: 'succeeded' })
  })

  it('applies it to a retry the invoked workflow waits for as well', async () => {
    // Arrange
    const main = workflow([{ stepId: 'nested', workflowId: 'inner', timeout: 1000 }])
    const inner: ArazzoWorkflow = { workflowId: 'inner', steps: [{ stepId: 'slow', operationId: 'a', onFailure: [{ name: 'again', type: 'retry', retryAfter: 60 }] }] }
    const running = start([main, inner], { answers: { a: answer(500) } })

    // Act
    await vi.advanceTimersByTimeAsync(1000)
    const result = running.result()
    running.controller.abort(new Error('clean up'))
    await running.done

    // Assert
    expect(result).toMatchObject({ status: 'failed', error: 'Step nested failed: No answer within 1 s' })
    expect(statuses(running.steps)).toEqual({ nested: 'failed', 'nested/slow': 'failed' })
    expect(running.steps[1]!.activity).toBeUndefined()
  })
})

describe('runWorkflow: stopping', () => {
  const stop = async (workflows: ArazzoWorkflow[], options: Parameters<typeof start>[1] = {}) => {
    const running = start(workflows, options)
    await vi.advanceTimersByTimeAsync(100)
    const active = running.steps.filter((step) => step.status !== 'pending').map((step) => step.status)
    running.controller.abort(new Error('by the user'))
    const result = await running.done
    return { active, result, steps: running.steps }
  }

  it('leaves no step waiting for a message', async () => {
    // Act
    const { active, result, steps } = await stop([workflow([{ stepId: 'wait', operationId: 'onOrderPlaced' }, { stepId: 'b', operationId: 'b' }])])

    // Assert
    expect(active).toEqual(['waiting'])
    expect(result).toEqual({ status: 'stopped', outputs: {}, error: 'Stopped' })
    expect(statuses(steps)).toEqual({ wait: 'failed', b: 'skipped' })
    expect(steps[0]).toMatchObject({ error: 'Stopped', activity: undefined })
  })

  it('leaves no step waiting for a retry', async () => {
    // Act
    const { active, result, steps } = await stop([workflow([{ stepId: 'a', operationId: 'a', onFailure: [{ name: 'again', type: 'retry', retryAfter: 60 }] }])], { answers: { a: answer(500) } })

    // Assert
    expect(active).toEqual(['waiting'])
    expect(result.status).toBe('stopped')
    expect(steps[0]).toMatchObject({ status: 'failed', error: 'Stopped', activity: undefined })
    expect(log).toEqual(['a'])
  })

  it('leaves no nested step running, nor the one that invoked it, and runs no action', async () => {
    // Act
    const { active, result, steps } = await stop(
      [workflow([{ stepId: 'nested', workflowId: 'inner', onFailure: [{ name: 'on', type: 'goto', stepId: 'b' }] }, { stepId: 'b', operationId: 'b' }]), { workflowId: 'inner', steps: [{ stepId: 'slow', operationId: 'a' }] }],
      { http: forever },
    )

    // Assert
    expect(active).toEqual(['running', 'running'])
    expect(result.status).toBe('stopped')
    expect(statuses(steps)).toEqual({ nested: 'failed', 'nested/slow': 'failed', b: 'skipped' })
  })

  it('calls and opens nothing when it is stopped already', async () => {
    // Arrange
    const { channels } = channelsWith()

    // Act
    const { result, steps } = await run([workflow([{ stepId: 'a', operationId: 'a' }, { stepId: 'wait', operationId: 'onOrderPlaced' }])], { channels, signal: AbortSignal.abort() })

    // Assert
    expect(result.status).toBe('stopped')
    expect(log).toEqual([])
    expect(statuses(steps)).toEqual({ a: 'skipped', wait: 'skipped' })
  })

  it('stops while it opens its channels', async () => {
    // Arrange
    const { channels } = channelsWith({ open: (_target, _root, signal) => aborted(signal) })

    // Act
    const { result, steps } = await stop([workflow([{ stepId: 'wait', operationId: 'onOrderPlaced' }])], { channels })

    // Assert
    expect(result.status).toBe('stopped')
    expect(statuses(steps)).toEqual({ wait: 'skipped' })
  })
})

describe('runWorkflow: request bodies', () => {
  const bodyOf = async (requestBody: ArazzoStep['requestBody'], inputs: Record<string, unknown> = {}) => {
    const { steps } = await run([workflow([{ stepId: 'a', operationId: 'a', requestBody }])], { inputs })
    return { body: calls.at(-1)?.body, step: steps[0]! }
  }

  it('replaces values by JSON Pointer and by JSONPath', async () => {
    // Arrange
    const payload = { id: null, 'a/b': { c: 1 }, items: [{ sku: 'A', qty: 1 }, { sku: 'B', qty: 1 }] }

    // Act
    const { body } = await bodyOf(
      {
        payload,
        replacements: [
          { target: '/id', value: '$inputs.id' },
          { target: '/a~1b/c', value: { nested: '$inputs.id' } },
          { target: '/items/0/qty', value: 10 },
          { target: "$.items[?(@.sku=='B')].qty", targetSelectorType: { type: 'jsonpath', version: 'rfc9535' }, value: 20 },
        ],
      },
      { id: 7 },
    )

    // Assert
    expect(body).toEqual({ id: 7, 'a/b': { c: { nested: 7 } }, items: [{ sku: 'A', qty: 10 }, { sku: 'B', qty: 20 }] })
    expect(payload.id).toBeNull()
  })

  it('leaves the value of an earlier step as it was', async () => {
    // Arrange
    const steps: ArazzoStep[] = [
      { stepId: 'a', operationId: 'a', outputs: { order: '$response.body' } },
      { stepId: 'b', operationId: 'b', requestBody: { payload: '$steps.a.outputs.order', replacements: [{ target: '/status', value: 'new' }] } },
    ]

    // Act
    const { steps: records } = await run([workflow(steps)], { answers: { a: answer(200, { status: 'old' }) } })

    // Assert
    expect(calls[1]!.body).toEqual({ status: 'new' })
    expect(records[0]!.outputs).toEqual({ order: { status: 'old' } })
  })

  it('replaces the whole payload with an empty pointer', async () => {
    // Act
    const { body } = await bodyOf({ payload: {}, replacements: [{ target: '', value: '$inputs.all' }] }, { all: [1, 2] })

    // Assert
    expect(body).toEqual([1, 2])
  })

  it.each([
    ['points outside the payload', { target: '/gone/deeper', value: 1 }, 'points outside the payload'],
    ['names no item of a list', { target: '/items/-', value: 1 }, 'points outside the payload'],
    ['is not a JSON Pointer', { target: 'a', value: 1 }, 'is not a JSON Pointer'],
    ['matches nothing', { target: '$.gone[*]', targetSelectorType: 'jsonpath', value: 1 }, 'matches nothing'],
    ['is XPath, and the payload JSON', { target: '/a/b', targetSelectorType: 'xpath', value: 1 }, 'needs XML'],
    ['is of an unknown type', { target: '/a/b', targetSelectorType: 'cel', value: 1 }, 'cannot apply cel'],
  ])('fails when a replacement %s', async (_, replacement, message) => {
    // Act
    const { step } = await bodyOf({ payload: { a: 1, items: [] }, replacements: [replacement] })

    // Assert
    expect(step.status).toBe('failed')
    expect(step.error).toContain(message)
    expect(calls).toEqual([])
  })

  it('does not change the input a replacement puts in the payload', async () => {
    // Arrange
    const inputs = { order: { status: 'old' } }

    // Act
    const { body } = await bodyOf({ payload: {}, replacements: [{ target: '/order', value: '$inputs.order' }, { target: '/order/status', value: 'new' }] }, inputs)

    // Assert
    expect(body).toEqual({ order: { status: 'new' } })
    expect(inputs).toEqual({ order: { status: 'old' } })
  })

  it('never writes to the object prototype', async () => {
    // Act
    const { step } = await bodyOf({ payload: {}, replacements: [{ target: '/__proto__/polluted', value: true }] })
    const polluted = ({} as AnyRecord).polluted
    delete (Object.prototype as AnyRecord).polluted

    // Assert
    expect(polluted).toBeUndefined()
    expect(step.status).toBe('failed')
  })

  it('reads a JSON payload written as a template', async () => {
    // Arrange: the spec's own example of a templated JSON body.
    const payload = '{\n  "petId": "{$inputs.id}",\n  "complete": false\n}'

    // Act
    const { body } = await bodyOf({ contentType: 'application/json', payload, replacements: [{ target: '/complete', value: true }] }, { id: 'p1' })

    // Assert
    expect(body).toEqual({ petId: 'p1', complete: true })
  })

  it('leaves other text payloads as text', async () => {
    // Act
    const bodies = [
      (await bodyOf({ contentType: 'application/xml', payload: '<id>{$inputs.id}</id>' }, { id: 5 })).body,
      (await bodyOf({ contentType: 'text/plain', payload: '{"a":1}' })).body,
      (await bodyOf({ contentType: 'application/json', payload: '$inputs.id' }, { id: '123' })).body,
    ]

    // Assert
    expect(bodies).toEqual(['<id>5</id>', '{"a":1}', '123'])
  })
})

describe('runWorkflow: with Vue', () => {
  it('runs documents behind readonly reactive proxies, as the plugin gets them', async () => {
    // Arrange
    const { channels, waiting } = channelsWith()
    const document = documentOf([
      workflow(
        [
          { stepId: 'wait', operationId: 'onOrderPlaced', correlationId: '$steps.order.outputs.id', dependsOn: ['order'], outputs: { all: '$message.payload' } },
          {
            stepId: 'order',
            operationId: 'placeOrder',
            requestBody: { payload: { lines: [{ sku: 'A', qty: 1 }] }, replacements: [{ target: '$.lines[*].qty', targetSelectorType: 'jsonpath', value: 3 }] },
            successCriteria: [{ context: '$response.body', condition: '$.id', type: 'jsonpath' }],
            outputs: { id: '$response.body#/id' },
          },
          { stepId: 'nested', workflowId: 'inner', dependsOn: ['wait'] },
        ],
        { outputs: { status: '$steps.wait.outputs.all#/status' } },
      ),
      { workflowId: 'inner', steps: [{ stepId: 'a', operationId: 'a' }] },
    ])
    const before = JSON.stringify(document)
    const running = start(document.workflows!, {
      document: readonly(reactive(document)) as ArazzoDocument,
      documents: readonly(reactive(structuredClone(documents))) as Record<string, unknown>,
      inputs: readonly(reactive({})),
      steps: reactive<StepRun[]>([]),
      channels,
      answers: { placeOrder: answer(201, { id: 'o1' }) },
    })

    // Act
    await vi.advanceTimersByTimeAsync(0)
    waiting[0]!.resolve({ header: {}, payload: { id: 'o1', status: 'Placed' } })
    const result = await running.done

    // Assert
    expect(result).toEqual({ status: 'succeeded', outputs: { status: 'Placed' }, error: undefined })
    expect(log).toEqual(['open orderPlaced', 'placeOrder', 'receive orderPlaced', 'a'])
    expect(calls[0]!.body).toEqual({ lines: [{ sku: 'A', qty: 3 }] })
    expect(statuses(running.steps)).toEqual({ order: 'succeeded', wait: 'succeeded', nested: 'succeeded', 'nested/a': 'succeeded' })
    expect(JSON.stringify(document)).toBe(before)
  })

  /** Every change a watcher of the records sees, as the progress view does. */
  const watched = () => {
    const steps = reactive<StepRun[]>([])
    const seen: string[] = []
    const last: Record<string, string> = {}
    const stop = watch(
      () => steps.map((step) => [step.path, step.status] as const),
      (now) => {
        for (const [path, status] of now) {
          if (last[path] !== status) {
            last[path] = status
            seen.push(`${path}: ${status}`)
          }
        }
      },
      { flush: 'sync' },
    )
    return { steps, seen, stop }
  }

  it('shows every change of status as it happens', async () => {
    // Arrange
    const { steps, seen, stop } = watched()
    const { channels, waiting } = channelsWith()
    const main = workflow([
      { stepId: 'order', operationId: 'placeOrder', onFailure: [{ name: 'again', type: 'retry', retryAfter: 1 }] },
      { stepId: 'nested', workflowId: 'inner' },
      { stepId: 'check', operationId: 'b' },
      { stepId: 'never', operationId: 'c' },
    ])
    const inner: ArazzoWorkflow = { workflowId: 'inner', steps: [{ stepId: 'placed', operationId: 'onOrderPlaced', timeout: 5000 }] }
    const running = start([main, inner], { steps, channels, answers: { placeOrder: [answer(503), answer(201)], b: answer(500) } })

    // Act
    await vi.advanceTimersByTimeAsync(1000)
    waiting[0]!.resolve({ header: {}, payload: {} })
    await running.done
    stop()

    // Assert
    expect(seen).toEqual([
      'order: pending',
      'nested: pending',
      'check: pending',
      'never: pending',
      'order: running',
      'order: failed',
      'order: waiting',
      'order: running',
      'order: succeeded',
      'nested: running',
      'nested/placed: pending',
      'nested/placed: running',
      'nested/placed: waiting',
      'nested/placed: running',
      'nested/placed: succeeded',
      'nested: succeeded',
      'check: running',
      'check: failed',
      'never: skipped',
    ])
  })

  it('shows the failure of a channel, and the steps left when it is stopped', async () => {
    // Arrange
    const failing = watched()
    const stopping = watched()
    const steps = [workflow([{ stepId: 'wait', operationId: 'onOrderPlaced' }, { stepId: 'after', operationId: 'a' }])]
    const { channels } = channelsWith({ open: async () => Promise.reject(new Error('No bridge')) })

    // Act
    await run(steps, { steps: failing.steps, channels })
    const running = start(steps, { steps: stopping.steps })
    await vi.advanceTimersByTimeAsync(0)
    running.controller.abort()
    await running.done
    failing.stop()
    stopping.stop()

    // Assert
    expect(failing.seen).toEqual(['wait: pending', 'after: pending', 'wait: running', 'wait: failed', 'after: skipped'])
    expect(stopping.seen.at(-1)).toBe('after: skipped')
    expect(stopping.seen).toContain('wait: failed')
  })
})

describe('runWorkflow: asking the reader', () => {
  const inputs = { type: 'object', properties: { user: { type: 'string' }, decision: { type: 'string', enum: ['approve', 'reject'] }, reason: { type: 'string' } }, required: ['decision'] }
  const review = workflow(
    [
      {
        stepId: 'details',
        operationId: 'a',
        outputs: { amount: '$response.body#/amount' },
        'x-ask': { message: 'Pay {$steps.details.outputs.amount} to {$inputs.user}?', inputs: ['decision', 'reason'] },
        onSuccess: [
          { name: 'approved', type: 'goto', stepId: 'approve', criteria: [{ condition: "$inputs.decision == 'approve'" }] },
          { name: 'rejected', type: 'goto', stepId: 'reject', criteria: [{ condition: "$inputs.decision == 'reject'" }] },
        ],
      } as ArazzoStep,
      { stepId: 'approve', operationId: 'b', onSuccess: [{ name: 'done', type: 'end' }] },
      { stepId: 'reject', operationId: 'c', requestBody: { payload: { reason: '$inputs.reason' } } },
    ],
    { inputs, outputs: { decision: '$inputs.decision' } },
  )
  const answers = { a: answer(200, { amount: 250 }) }

  it('waits after the step, with its question filled in, and branches on the answer', async () => {
    // Arrange
    const ask = vi.fn(async () => ({ decision: 'reject', reason: 'Too much' }))

    // Act
    const { steps, result } = await run([review], { answers, inputs: { user: 'Ada' }, ask })

    // Assert
    expect(ask.mock.calls).toEqual([[{ path: 'details', message: 'Pay 250 to Ada?', document: expect.anything(), schema: { type: 'object', properties: { decision: inputs.properties.decision, reason: inputs.properties.reason }, required: ['decision'] } }]])
    expect(statuses(steps)).toEqual({ details: 'succeeded', approve: 'skipped', reject: 'succeeded' })
    expect(calls.at(-1)!.body).toEqual({ reason: 'Too much' })
    expect(result).toMatchObject({ status: 'succeeded', outputs: { decision: 'reject' } })
  })

  it('lets the reader think for longer than the step may take, and stops while waiting', async () => {
    // Arrange
    const slow = { ...review, steps: [{ ...review.steps![0]!, timeout: 1000 }, ...review.steps!.slice(1)] }
    const { steps, controller, done } = start([slow], { answers, ask: () => new Promise(() => undefined) })

    // Act
    await vi.advanceTimersByTimeAsync(600_000)
    const waiting = { ...steps[0]! }
    controller.abort(new Error('Stopped'))
    const result = await done

    // Assert
    expect(waiting).toMatchObject({ status: 'waiting', activity: 'Waiting for your answer' })
    expect(statuses(steps)).toEqual({ details: 'failed', approve: 'skipped', reject: 'skipped' })
    expect(steps[0]!.error).toBe('Stopped')
    expect(result.status).toBe('stopped')
  })

  it('puts the time limit of the steps invoking the workflow on hold as well, and no longer than that', async () => {
    // Arrange: the outer limits have 400 ms left when the reader is asked, and what follows takes longer.
    const after = (milliseconds: number): HttpTransport => () => new Promise((resolve) => setTimeout(() => resolve(answer(200, { amount: 250 })), milliseconds))
    const main = workflow([{ stepId: 'nested', workflowId: 'middle', timeout: 1000 }])
    const middle: ArazzoWorkflow = { workflowId: 'middle', steps: [{ stepId: 'inner', workflowId: 'review', timeout: 1000 }] }
    const begin = (rest: number) => {
      const ask = vi.fn(() => new Promise<AnyRecord>((resolve) => setTimeout(() => resolve({ decision: 'approve' }), 60_000)))
      return run([main, middle, { ...review, workflowId: 'review' }], { answers: { a: after(600), b: after(rest) }, ask })
    }

    // Act
    const [inTime, late] = [await begin(300), await begin(500)]

    // Assert
    expect(inTime.result.status).toBe('succeeded')
    expect(late.result).toMatchObject({ status: 'failed', error: 'Step nested failed: No answer within 1 s' })
  })

  it('stops while a nested workflow asks, and leaves no time limit behind', async () => {
    // Arrange
    const main = workflow([{ stepId: 'nested', workflowId: 'review', timeout: 1000 }])
    const { steps, controller, done } = start([main, { ...review, workflowId: 'review' }], { answers, ask: () => new Promise(() => undefined) })
    await vi.advanceTimersByTimeAsync(600_000)

    // Act
    controller.abort(new Error('Stopped'))

    // Assert
    expect((await done).status).toBe('stopped')
    expect(statuses(steps)).toEqual({ nested: 'failed', 'nested/details': 'failed', 'nested/approve': 'skipped', 'nested/reject': 'skipped' })
  })

  it.each([
    ['given by the step', [{ name: 'decision', value: 'reject' }, { name: 'reason', value: '' }]],
    ['given by the reader', []],
  ])('lets the calling workflow read the answer, %s', async (_, parameters) => {
    // Arrange
    const main = workflow([
      {
        stepId: 'nested',
        workflowId: 'review',
        parameters,
        onSuccess: [{ name: 'rejected', type: 'goto', stepId: 'close', criteria: [{ condition: "$workflows.review.inputs.decision == 'reject'" }] }],
      },
      { stepId: 'pay', operationId: 'getOrder' },
      { stepId: 'close', operationId: 'login' },
    ])

    // Act
    const { result } = await run([main, { ...review, workflowId: 'review' }], { answers, ask: async () => ({ decision: 'reject' }) })

    // Assert
    expect(log).toEqual(['a', 'c', 'login'])
    expect(result).toEqual({ status: 'succeeded', outputs: {}, error: undefined })
  })

  it('keeps the answer for the caller when the workflow goes to another one', async () => {
    // Arrange
    const main = workflow([{ stepId: 'nested', workflowId: 'review' }], { outputs: { decision: '$workflows.review.inputs.decision' } })
    const handsOver = { ...review, workflowId: 'review', steps: [{ ...review.steps![0]!, onSuccess: [{ name: 'on', type: 'goto', workflowId: 'other', parameters: [{ name: 'decision', value: 'other' }] }] } as ArazzoStep] }

    // Act
    const { result } = await run([main, handsOver, { workflowId: 'other', steps: [{ stepId: 'b', operationId: 'b' }] }], { answers, ask: async () => ({ decision: 'reject' }) })

    // Assert
    expect(result.outputs).toEqual({ decision: 'reject' })
  })

  it('lets a step read the answer given in the workflow its retry runs first', async () => {
    // Arrange
    const main = workflow([
      {
        stepId: 'act',
        operationId: 'getOrder',
        parameters: [{ name: 'decision', in: 'query', value: '$workflows.review.inputs.decision' }],
        onFailure: [{ name: 'review', type: 'retry', workflowId: 'review' }],
      },
    ])

    // Act
    await run([main, { ...review, workflowId: 'review' }], { answers: { ...answers, getOrder: [answer(500), answer()] }, ask: async () => ({ decision: 'approve' }) })

    // Assert
    expect(calls.at(-1)!.parameters).toEqual([{ name: 'decision', in: 'query', value: 'approve' }])
  })

  it('does not ask for what the run was started with', async () => {
    // Arrange
    const ask = vi.fn(async () => ({}))

    // Act
    const { steps } = await run([review], { answers, inputs: { decision: 'approve', reason: '' }, ask })

    // Assert
    expect(ask).not.toHaveBeenCalled()
    expect(statuses(steps)).toEqual({ details: 'succeeded', approve: 'succeeded', reject: 'skipped' })
  })

  it('asks again when the workflow comes back to the step, without the last answer', async () => {
    // Arrange: rejecting starts over.
    const again = { ...review, steps: [...review.steps!.slice(0, 2), { ...review.steps![2]!, onSuccess: [{ name: 'again', type: 'goto', stepId: 'details' }] }] }
    const given = [{ decision: 'reject', reason: 'Why?' }, { decision: 'reject' }, { decision: 'approve' }]
    const ask = vi.fn(async () => given.shift()!)

    // Act
    const { result } = await run([again], { answers, ask })

    // Assert
    expect(ask).toHaveBeenCalledTimes(3)
    expect(calls.filter((call) => call.target.operation!.operationId === 'c').map((call) => call.body)).toEqual([{ reason: 'Why?' }, {}])
    expect(result).toMatchObject({ status: 'succeeded', outputs: { decision: 'approve' } })
  })

  describe('when a retry runs the step that asks first', () => {
    const retried = { ...review, steps: [review.steps![0]!, { ...review.steps![1]!, onFailure: [{ name: 'refresh', type: 'retry', stepId: 'details' }] } as ArazzoStep, review.steps![2]!] }
    const refreshed = { a: [answer(200, { amount: 250 }), answer(200, { amount: 900 })], b: [answer(503), answer()] }

    it('asks again, about what the step found this time', async () => {
      // Arrange
      const ask = vi.fn(async (_: { message?: string }) => ({ decision: 'approve' }))

      // Act
      const { result } = await run([retried], { answers: refreshed, inputs: { user: 'Ada' }, ask })

      // Assert
      expect(log).toEqual(['a', 'b', 'a', 'b'])
      expect(ask.mock.calls.map(([question]) => question.message)).toEqual(['Pay 250 to Ada?', 'Pay 900 to Ada?'])
      expect(result.status).toBe('succeeded')
    })

    const [details, approve, reject] = retried.steps as [ArazzoStep, ArazzoStep, ArazzoStep]
    const [approved, rejected] = details.onSuccess as [AnyRecord, AnyRecord]
    const deciding = (...onSuccess: AnyRecord[]) => ({ ...details, onSuccess }) as ArazzoStep

    it.each<[string, ArazzoStep[], string[]]>([
      ['a step', [details, approve, reject], ['a', 'b', 'a', 'c']],
      ['the end', [deciding(approved, { ...rejected, type: 'end', stepId: undefined }), approve, reject], ['a', 'b', 'a']],
      ['another workflow', [deciding(approved, { ...rejected, stepId: undefined, workflowId: 'other' }), approve, reject], ['a', 'b', 'a', 'login']],
      ['no action, so to the next step', [deciding(approved), reject, approve], ['a', 'b', 'a', 'c', 'b']],
    ])('follows another answer than the last, which leads to %s', async (_, steps, expected) => {
      // Arrange: where rejecting goes on to approving, that has its own way out.
      const given = ['approve', 'reject']
      const other: ArazzoWorkflow = { workflowId: 'other', steps: [{ stepId: 'login', operationId: 'login' }] }

      // Act
      const { result, steps: records } = await run([{ ...retried, steps }, other], { answers: refreshed, ask: async () => ({ decision: given.shift() }) })

      // Assert
      expect(log).toEqual(expected)
      expect(result).toMatchObject({ status: 'succeeded', error: undefined })
      expect(records.filter((record) => record.status === 'waiting' || record.activity)).toEqual([])
    })

    it('keeps to the retry limit when the new answer leads to the step again', async () => {
      // Arrange
      const given = [{ decision: 'approve' }, { decision: 'approve', reason: 'Still fine' }]

      // Act
      const { result } = await run([retried], { answers: { ...refreshed, b: answer(503) }, ask: async () => given.shift()! })

      // Assert
      expect(log).toEqual(['a', 'b', 'a', 'b'])
      expect(result).toMatchObject({ status: 'failed', error: 'Step approve failed: HTTP 503' })
    })

    it.each<[string, AnyRecord[], string, string[]]>([
      ['tries again when it has no actions', [], 'reject', ['b', 'a', 'b']],
      ['tries again when the answer leads back', [approved], 'approve', ['b', 'a', 'b']],
      ['follows the answer', [{ ...rejected, type: 'end', stepId: undefined }], 'reject', ['b', 'a']],
      ['goes on to the next step when the answer has no action', [approved], 'reject', ['b', 'a', 'c']],
    ])('%s, after a question only asked for the retry', async (_, actions, decision, expected) => {
      // Act
      const { result } = await run([{ ...retried, steps: [approve, deciding(...actions), reject] }], { answers: { ...refreshed, b: [answer(503), answer()] }, ask: async () => ({ decision }) })

      // Assert
      expect(log).toEqual(expected)
      expect(result.status).toBe('succeeded')
    })

    describe('in a workflow it invokes', () => {
      const asks: ArazzoWorkflow = { ...review, workflowId: 'review', steps: [{ ...details, onSuccess: undefined } as ArazzoStep] }
      const when = (decision: string, action: AnyRecord) => ({ name: decision, criteria: [{ condition: `$workflows.review.inputs.decision == '${decision}'` }], ...action })
      const nested: ArazzoStep = { stepId: 'nested', workflowId: 'review' }
      const act = { ...approve, onFailure: [{ name: 'refresh', type: 'retry', stepId: 'nested' }] } as ArazzoStep

      it.each([
        ['approve', ['a', 'login', 'b', 'a', 'b']],
        ['reject', ['a', 'login', 'b', 'a', 'login', 'c']],
      ])('follows only another answer than the last, which a later step acts on (%s)', async (second, expected) => {
        // Arrange
        const load = { stepId: 'load', operationId: 'login', onSuccess: [when('approve', { type: 'goto', stepId: 'approve' }), when('reject', { type: 'goto', stepId: 'reject' })] } as ArazzoStep
        const given = ['approve', second]

        // Act
        const { result } = await run([workflow([nested, load, act, reject]), asks], { answers: refreshed, ask: async () => ({ decision: given.shift() }) })

        // Assert
        expect(log).toEqual(expected)
        expect(result.status).toBe('succeeded')
      })

      it.each([
        ['tries again after the same question', 'open', ['b', 'c', 'login', 'a', 'b', 'c', 'a']],
        ['follows the same answer to another question', 'withdrawn', ['b', 'c', 'login', 'a', 'b', 'c', 'login', 'getOrder']],
      ])('%s', async (_, second, expected) => {
        // Arrange: a withdrawn order is asked about in a step of its own.
        const question = (stepId: string, input: string): ArazzoStep => ({ stepId, operationId: 'c', 'x-ask': { inputs: [input] }, onSuccess: [{ name: 'done', type: 'end' }] }) as ArazzoStep
        const either: ArazzoWorkflow = {
          workflowId: 'review',
          inputs: { type: 'object', properties: { approve: { type: 'boolean' }, reject: { type: 'boolean' } } },
          steps: [
            { stepId: 'state', operationId: 'b', onSuccess: [{ name: 'withdrawn', type: 'goto', stepId: 'cancel', criteria: [{ condition: "$response.body#/state == 'withdrawn'" }] }] },
            question('sign', 'approve'),
            question('cancel', 'reject'),
          ],
        }
        const to = (input: string) => ({ name: input, type: 'goto', stepId: input, criteria: [{ condition: `$workflows.review.inputs.${input} == true` }] })
        const main = workflow([
          nested,
          { stepId: 'verify', operationId: 'login', onSuccess: [to('reject'), to('approve')] } as ArazzoStep,
          { ...act, operationId: 'a' },
          { stepId: 'reject', operationId: 'getOrder' },
        ])

        // Act
        const { result } = await run([main, either], {
          answers: { b: [answer(200, { state: 'open' }), answer(200, { state: second })], a: [answer(503), answer()] },
          ask: async ({ schema }) => Object.fromEntries(Object.keys(schema.properties!).map((name) => [name, true])),
        })

        // Assert
        expect(log).toEqual(expected)
        expect(result.status).toBe('succeeded')
      })

      it('follows an answer that is only asked for the retry', async () => {
        // Arrange
        const confirm = { ...nested, onSuccess: [when('reject', { type: 'end' })] } as ArazzoStep

        // Act
        const { result } = await run([workflow([act, confirm]), asks], { answers: refreshed, ask: async () => ({ decision: 'reject' }) })

        // Assert
        expect(log).toEqual(['b', 'a'])
        expect(result.status).toBe('succeeded')
      })
    })

    it('does not try again without an answer', async () => {
      // Arrange
      const ask = vi.fn().mockResolvedValueOnce({ decision: 'approve' }).mockRejectedValueOnce(new Error('No form'))

      // Act
      const { result, steps } = await run([retried], { answers: refreshed, ask })

      // Assert
      expect(log).toEqual(['a', 'b', 'a'])
      expect(steps[0]).toMatchObject({ status: 'failed', error: 'No form' })
      expect(result).toMatchObject({ status: 'failed', error: 'Step details failed: No form' })
    })
  })

  it.each([
    ['nobody can be asked', review, undefined, 'It needs decision, reason, and nobody can be asked'],
    ['the workflow has no such input', { ...review, inputs: { type: 'object', properties: { decision: {} } } }, async () => ({}), 'It asks for reason, which the workflow has no input for'],
    ['the question cannot be put', review, () => Promise.reject(new Error('No form')), 'No form'],
  ])('fails the step when %s', async (_, asking, ask, error) => {
    // Act
    const { steps, result } = await run([asking], { answers, ask })

    // Assert
    expect(steps[0]).toMatchObject({ status: 'failed', error })
    expect(result).toMatchObject({ status: 'failed', error: `Step details failed: ${error}` })
    expect(statuses(steps)).toMatchObject({ approve: 'skipped', reject: 'skipped' })
  })

  it('asks with the extension it is told to', async () => {
    // Arrange
    const { 'x-ask': question, ...step } = review.steps![0] as AnyRecord
    const ask = vi.fn(async () => ({ decision: 'approve' }))

    // Act
    await run([{ ...review, steps: [{ ...step, 'x-question': question } as ArazzoStep, ...review.steps!.slice(1)] }], { answers, ask, askExtension: 'x-question' })

    // Assert
    expect(ask).toHaveBeenCalledOnce()
  })
})
