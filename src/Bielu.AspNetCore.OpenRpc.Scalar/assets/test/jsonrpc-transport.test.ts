import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { buildJsonRpcRequest, type RequestParam } from '../src/helpers/request'
import {
  DEFAULT_TIMEOUT_MS,
  JsonRpcSocket,
  callOverHttp,
  toOutcome,
  type FetchLike,
  type SocketEvent,
} from '../src/helpers/jsonrpc-transport'
import { fakeSockets } from './support/fake-socket'

/** A request by position (an id) or a notification (no id), built as the console builds them. */
const buildRequest = (method: string, params: unknown[] | Record<string, unknown> | undefined, id: string | number | undefined) =>
  buildJsonRpcRequest(
    method,
    Array.isArray(params) ? params.map((value): RequestParam => ({ value })) : Object.entries(params ?? {}).map(([name, value]) => ({ name, value })),
    Array.isArray(params) ? 'by-position' : 'by-name',
    id ?? null,
  )

/** A clock the test moves by hand. */
const manualClock = () => {
  let time = 0
  return { now: () => time, advance: (ms: number) => (time += ms) }
}

beforeEach(() => {
  vi.useFakeTimers()
})
afterEach(() => {
  vi.useRealTimers()
})

describe('toOutcome', () => {
  it('toOutcome_Result_IsAResult', () => {
    // Act / Assert
    expect(toOutcome({ jsonrpc: '2.0', result: 3, id: 1 }, 5)).toMatchObject({ kind: 'result', result: 3, durationMs: 5 })
  })

  it('toOutcome_NullResult_IsStillAResult', () => {
    // Act / Assert
    expect(toOutcome({ jsonrpc: '2.0', result: null, id: 1 }, 0)).toMatchObject({ kind: 'result', result: null })
  })

  it('toOutcome_Error_IsAnErrorWithCodeMessageAndData', () => {
    // Act
    const outcome = toOutcome({ jsonrpc: '2.0', error: { code: 1, message: 'Division by zero.', data: { b: 0 } }, id: 1 }, 2)

    // Assert
    expect(outcome).toMatchObject({ kind: 'error', error: { code: 1, message: 'Division by zero.', data: { b: 0 } } })
  })

  it('toOutcome_MalformedErrorOrNoResult_IsAFailure', () => {
    // Act / Assert
    expect(toOutcome({ jsonrpc: '2.0', error: 'boom' }, 0)).toMatchObject({ kind: 'failure', message: expect.stringMatching(/Error Object/) })
    expect(toOutcome({ id: 1 }, 0)).toMatchObject({ kind: 'failure', message: expect.stringMatching(/not a JSON-RPC/) })
    expect(toOutcome('text', 0).kind).toBe('failure')
  })
})

describe('callOverHttp', () => {
  const response = (status: number, body: string, statusText = '') => ({
    ok: status >= 200 && status < 300,
    status,
    statusText,
    text: () => Promise.resolve(body),
  })

  it('callOverHttp_Result_PostsJsonAndReadsTheResult', async () => {
    // Arrange
    const clock = manualClock()
    const fetch = vi.fn<FetchLike>(async () => {
      clock.advance(12)
      return response(200, '{"jsonrpc":"2.0","result":3,"id":1}')
    })

    // Act
    const outcome = await callOverHttp('http://localhost/rpc', buildRequest('add', [1, 2], 1), { fetch, now: clock.now })

    // Assert
    expect(outcome).toMatchObject({ kind: 'result', result: 3, durationMs: 12, status: 200 })
    const [url, init] = fetch.mock.calls[0]!
    expect(url).toBe('http://localhost/rpc')
    expect(init.method).toBe('POST')
    expect(init.headers['Content-Type']).toBe('application/json')
    expect(JSON.parse(init.body)).toEqual({ jsonrpc: '2.0', method: 'add', params: [1, 2], id: 1 })
  })

  it.each([
    ['{"jsonrpc":"2.0","id":99,"result":3}', /ID does not match/],
    ['{"jsonrpc":"2.0","id":"1","result":3}', /ID does not match/],
    ['{"jsonrpc":"2.0","result":3}', /ID does not match/],
    ['{"jsonrpc":"2.0","id":null,"result":3}', /ID does not match/],
    ['{"jsonrpc":"2.0","id":99,"error":{"code":1,"message":"Wrong call"}}', /ID does not match/],
    ['{"jsonrpc":"1.0","id":1,"result":3}', /not a JSON-RPC 2.0 response/],
    ['{"result":3}', /not a JSON-RPC 2.0 response/],
  ])('callOverHttp_InvalidResponse_DoesNotAttributeItToTheCall (%s)', async (body, message) => {
    // Arrange
    const fetch: FetchLike = async () => response(200, body)

    // Act
    const outcome = await callOverHttp('http://x', buildRequest('add', [], 1), { fetch })

    // Assert
    expect(outcome).toMatchObject({ kind: 'failure', message: expect.stringMatching(message), body })
  })

  it('callOverHttp_ErrorWithNullId_PreservesTheProtocolError', async () => {
    // Arrange
    const fetch: FetchLike = async () => response(400, '{"jsonrpc":"2.0","id":null,"error":{"code":-32700,"message":"Parse error"}}')

    // Act
    const outcome = await callOverHttp('http://x', buildRequest('add', [], 1), { fetch })

    // Assert
    expect(outcome).toMatchObject({ kind: 'error', error: { code: -32700, message: 'Parse error' }, status: 400 })
  })

  it('callOverHttp_NotificationWithResult_Fails', async () => {
    // Arrange
    const fetch: FetchLike = async () => response(200, '{"jsonrpc":"2.0","result":3}')

    // Act
    const outcome = await callOverHttp('http://x', buildRequest('add', [], undefined), { fetch })

    // Assert
    expect(outcome).toMatchObject({ kind: 'failure', message: 'The server returned a response to a notification.' })
  })

  it('callOverHttp_ErrorWithNon2xx_ReadsTheJsonRpcError', async () => {
    // Arrange
    const fetch: FetchLike = async () => response(500, '{"jsonrpc":"2.0","error":{"code":-32603,"message":"Internal error"},"id":1}')

    // Act
    const outcome = await callOverHttp('http://x', buildRequest('add', [], 1), { fetch })

    // Assert
    expect(outcome).toMatchObject({ kind: 'error', error: { code: -32603 }, status: 500 })
  })

  it('callOverHttp_Non2xxWithoutJsonRpcBody_IsAFailureWithStatusAndBody', async () => {
    // Arrange
    const fetch: FetchLike = async () => response(404, 'Not here', 'Not Found')

    // Act
    const outcome = await callOverHttp('http://x', buildRequest('add', [], 1), { fetch })

    // Assert
    expect(outcome).toMatchObject({ kind: 'failure', message: 'HTTP 404 Not Found', status: 404, body: 'Not here' })
  })

  it('callOverHttp_Non2xxWithJsonThatIsNoResponse_SaysTheStatus', async () => {
    // Arrange
    const fetch: FetchLike = async () => response(400, '{"title":"Bad Request"}')

    // Act
    const outcome = await callOverHttp('http://x', buildRequest('add', [], 1), { fetch })

    // Assert
    expect(outcome).toMatchObject({ kind: 'failure', message: expect.stringMatching(/^HTTP 400: .*not a JSON-RPC/), status: 400 })
  })

  it('callOverHttp_Non2xxWithEmptyBody_IsAFailure', async () => {
    // Arrange
    const fetch: FetchLike = async () => response(503, '')

    // Act / Assert
    expect(await callOverHttp('http://x', buildRequest('n', undefined, undefined), { fetch })).toMatchObject({
      kind: 'failure',
      message: 'HTTP 503',
    })
  })

  it('callOverHttp_MalformedJson_IsAFailureWithTheBody', async () => {
    // Arrange
    const fetch: FetchLike = async () => response(200, '{nope')

    // Act
    const outcome = await callOverHttp('http://x', buildRequest('add', [], 1), { fetch })

    // Assert
    expect(outcome).toMatchObject({ kind: 'failure', message: 'The response is not valid JSON.', body: '{nope' })
  })

  it('callOverHttp_NotificationWithEmptyBody_IsSent', async () => {
    // Arrange
    const fetch: FetchLike = async () => response(204, '')

    // Act / Assert
    expect(await callOverHttp('http://x', buildRequest('log', { m: 1 }, undefined), { fetch })).toMatchObject({ kind: 'sent', status: 204 })
  })

  it('callOverHttp_RequestWithEmptyBody_IsAFailure', async () => {
    // Arrange
    const fetch: FetchLike = async () => response(200, '')

    // Act / Assert
    expect(await callOverHttp('http://x', buildRequest('add', [], 1), { fetch })).toMatchObject({
      kind: 'failure',
      message: 'The server sent an empty response.',
    })
  })

  it('callOverHttp_NetworkError_MentionsCors', async () => {
    // Arrange
    const fetch: FetchLike = async () => {
      throw new TypeError('Failed to fetch')
    }

    // Act
    const outcome = await callOverHttp('http://x', buildRequest('add', [], 1), { fetch })

    // Assert
    expect(outcome).toMatchObject({ kind: 'failure', message: expect.stringMatching(/Failed to fetch.*CORS/) })
  })

  it('callOverHttp_NoAnswerInTime_AbortsAndTimesOut', async () => {
    // Arrange
    let signal: AbortSignal | undefined
    const fetch: FetchLike = (_, init) =>
      new Promise((_resolve, reject) => {
        signal = init.signal
        init.signal?.addEventListener('abort', () => reject(new Error('aborted')))
      })

    // Act
    const pending = callOverHttp('http://x', buildRequest('add', [], 1), { fetch, timeoutMs: 50 })
    await vi.advanceTimersByTimeAsync(50)
    const outcome = await pending

    // Assert
    expect(signal?.aborted).toBe(true)
    expect(outcome).toMatchObject({ kind: 'failure', message: 'No response within 50 ms.' })
  })

  it('callOverHttp_NoFetch_IsAFailure', async () => {
    // Arrange
    vi.stubGlobal('fetch', undefined)

    // Act
    const outcome = await callOverHttp('http://x', buildRequest('add', [], 1))

    // Assert
    expect(outcome).toMatchObject({ kind: 'failure', message: 'This browser has no fetch.' })
    vi.unstubAllGlobals()
  })
})

describe('JsonRpcSocket', () => {
  const connected = async (options: { timeoutMs?: number } = {}) => {
    const { sockets, createSocket } = fakeSockets()
    const events: SocketEvent[] = []
    const clock = manualClock()
    const socket = new JsonRpcSocket('ws://localhost/rpc', { createSocket, now: clock.now, onEvent: (event) => events.push(event), ...options })
    const connecting = socket.connect()
    sockets[0]!.open()
    await connecting
    return { socket, fake: sockets[0]!, events, clock, sockets }
  }

  it('connect_WaitsForOpen', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const socket = new JsonRpcSocket('ws://x', { createSocket })
    let opened = false

    // Act
    const connecting = socket.connect().then(() => (opened = true))
    await Promise.resolve()
    const before = opened
    sockets[0]!.open()
    await connecting

    // Assert
    expect(before).toBe(false)
    expect(socket.state).toBe('open')
    expect(sockets[0]!.url).toBe('ws://x')
  })

  it('connect_WhenOpen_ReusesTheSocket', async () => {
    // Arrange
    const { socket, sockets } = await connected()

    // Act
    await socket.connect()

    // Assert
    expect(sockets).toHaveLength(1)
  })

  it('connect_WhileConnecting_SharesTheAttempt', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const socket = new JsonRpcSocket('ws://x', { createSocket })

    // Act
    const first = socket.connect()
    const second = socket.connect()
    sockets[0]!.open()

    // Assert
    await expect(Promise.all([first, second])).resolves.toEqual([undefined, undefined])
    expect(sockets).toHaveLength(1)
    expect(socket.state).toBe('open')
  })

  it('connect_SharedAttemptClosedBeforeOpen_RejectsEveryCallerAndReconnectsAfresh', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const socket = new JsonRpcSocket('ws://x', { createSocket })
    const first = socket.connect()
    const second = socket.connect()

    // Act
    sockets[0]!.drop(1006, 'refused')

    // Assert
    await expect(first).rejects.toThrow('Could not connect to ws://x (refused).')
    await expect(second).rejects.toThrow('Could not connect to ws://x (refused).')
    const again = socket.connect()
    expect(sockets).toHaveLength(2)
    sockets[1]!.open()
    await expect(again).resolves.toBeUndefined()
  })

  it('connect_AfterCloseWhileConnecting_OpensANewSocket', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const socket = new JsonRpcSocket('ws://x', { createSocket })
    const first = socket.connect()
    socket.close()
    await expect(first).rejects.toThrow(/closed before it opened/)

    // Act
    const again = socket.connect()
    sockets[1]!.open()

    // Assert
    await expect(again).resolves.toBeUndefined()
    expect(sockets).toHaveLength(2)
  })

  it('connect_ClosedBeforeOpen_Rejects', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const socket = new JsonRpcSocket('ws://x', { createSocket })

    // Act
    const connecting = socket.connect()
    sockets[0]!.drop(1006, 'refused')

    // Assert
    await expect(connecting).rejects.toThrow('Could not connect to ws://x (refused).')
    expect(socket.state).toBe('closed')
  })

  it('connect_FactoryThrows_Rejects', async () => {
    // Arrange
    const socket = new JsonRpcSocket('ws://x', {
      createSocket: () => {
        throw new SyntaxError('bad url')
      },
    })

    // Act / Assert
    await expect(socket.connect()).rejects.toThrow('bad url')
    expect(socket.state).toBe('closed')
  })

  it('close_WhileConnecting_RejectsTheConnect', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const socket = new JsonRpcSocket('ws://x', { createSocket })
    const connecting = socket.connect()

    // Act
    socket.close()

    // Assert
    await expect(connecting).rejects.toThrow(/closed before it opened/)
    expect(sockets[0]!.closed).toBe(true)
  })

  it('call_OwnTimeout_OverridesTheSocketsDefault', async () => {
    // Arrange
    const { socket, clock } = await connected({ timeoutMs: 1000 })

    // Act
    const pending = socket.call(buildRequest('slow', [], 1), { timeoutMs: 50 })
    clock.advance(50)
    vi.advanceTimersByTime(50)

    // Assert
    await expect(pending).resolves.toEqual({ kind: 'failure', message: 'No response within 50 ms.', durationMs: 50 })
    expect(socket.pendingCount).toBe(0)
  })

  it('call_CorrelatesResponsesById_InAnyOrder', async () => {
    // Arrange
    const { socket, fake, clock } = await connected()

    // Act
    const first = socket.call(buildRequest('add', [1, 2], 1))
    const second = socket.call(buildRequest('add', [3, 4], 2))
    clock.advance(7)
    fake.receive({ jsonrpc: '2.0', result: 7, id: 2 })
    fake.receive({ jsonrpc: '2.0', result: 3, id: 1 })

    // Assert
    expect(await first).toMatchObject({ kind: 'result', result: 3 })
    expect(await second).toMatchObject({ kind: 'result', result: 7, durationMs: 7 })
    expect(fake.requests.map((request) => request.id)).toEqual([1, 2])
    expect(socket.pendingCount).toBe(0)
  })

  it.each([undefined, '1.0'])('call_InvalidResponseVersion_FailsTheMatchingCall (%s)', async (jsonrpc) => {
    // Arrange
    const { socket, fake } = await connected()

    // Act
    const invalid = socket.call(buildRequest('add', [1, 2], 1))
    const valid = socket.call(buildRequest('add', [3, 4], 2))
    fake.receive([{ jsonrpc, result: 3, id: 1 }, { jsonrpc: '2.0', result: 7, id: 2 }])

    // Assert
    await expect(invalid).resolves.toMatchObject({ kind: 'failure', message: 'The response is not a JSON-RPC 2.0 response.' })
    await expect(valid).resolves.toMatchObject({ kind: 'result', result: 7 })
    expect(socket.pendingCount).toBe(0)
  })

  it('call_IdsOfDifferentTypes_DoNotCollide', async () => {
    // Arrange
    const { socket, fake, events } = await connected()

    // Act
    const numeric = socket.call(buildRequest('a', [], 1))
    fake.receive({ jsonrpc: '2.0', result: 'string id', id: '1' })
    fake.receive({ jsonrpc: '2.0', result: 'numeric id', id: 1 })

    // Assert
    expect(await numeric).toMatchObject({ result: 'numeric id' })
    expect(events.filter((event) => event.kind === 'unmatched')).toHaveLength(1)
  })

  it('call_ErrorResponse_IsAnError', async () => {
    // Arrange
    const { socket, fake } = await connected()

    // Act
    const call = socket.call(buildRequest('divide', [1, 0], 5))
    fake.receive({ jsonrpc: '2.0', error: { code: 1, message: 'Division by zero.' }, id: 5 })

    // Assert
    expect(await call).toMatchObject({ kind: 'error', error: { code: 1, message: 'Division by zero.' } })
  })

  it('call_NoResponseInTime_TimesOutAndForgetsTheCall', async () => {
    // Arrange
    const { socket, fake, events } = await connected({ timeoutMs: 100 })

    // Act
    const call = socket.call(buildRequest('slow', [], 9))
    await vi.advanceTimersByTimeAsync(100)
    fake.receive({ jsonrpc: '2.0', result: 'late', id: 9 })

    // Assert
    expect(await call).toMatchObject({ kind: 'failure', message: 'No response within 100 ms.' })
    expect(socket.pendingCount).toBe(0)
    expect(events.at(-1)).toMatchObject({ kind: 'unmatched' })
  })

  it('call_DefaultTimeout_Applies', async () => {
    // Arrange
    const { socket } = await connected()

    // Act
    const call = socket.call(buildRequest('slow', [], 1))
    await vi.advanceTimersByTimeAsync(DEFAULT_TIMEOUT_MS)

    // Assert
    expect(await call).toMatchObject({ kind: 'failure' })
  })

  it('call_Notification_ResolvesOnceSentWithoutWaiting', async () => {
    // Arrange
    const { socket, fake } = await connected()

    // Act
    const outcome = await socket.call(buildRequest('log', ['hi'], undefined))

    // Assert
    expect(outcome.kind).toBe('sent')
    expect(fake.requests[0]).not.toHaveProperty('id')
    expect(socket.pendingCount).toBe(0)
  })

  it('call_NotConnected_IsAFailure', async () => {
    // Arrange
    const socket = new JsonRpcSocket('ws://x', { createSocket: fakeSockets().createSocket })

    // Act / Assert
    expect(await socket.call(buildRequest('a', [], 1))).toMatchObject({ kind: 'failure', message: 'Not connected. Connect first.' })
  })

  it('call_DuplicateIdStillWaiting_IsAFailure', async () => {
    // Arrange
    const { socket } = await connected()
    void socket.call(buildRequest('a', [], 1))

    // Act / Assert
    expect(await socket.call(buildRequest('a', [], 1))).toMatchObject({ kind: 'failure', message: expect.stringMatching(/still waiting/) })
  })

  it('call_SendThrows_IsAFailure', async () => {
    // Arrange
    const { socket, fake } = await connected()
    fake.readyState = 2

    // Act / Assert
    expect(await socket.call(buildRequest('a', [], 1))).toMatchObject({ kind: 'failure', message: expect.stringMatching(/could not be sent: not open/) })
  })

  it('close_FailsWaitingCallsAndClosesTheSocket', async () => {
    // Arrange
    const { socket, fake } = await connected()
    const call = socket.call(buildRequest('a', [], 1))

    // Act
    socket.close()

    // Assert
    expect(await call).toMatchObject({ kind: 'failure', message: expect.stringMatching(/closed/) })
    expect(fake.closed).toBe(true)
    expect(socket.state).toBe('closed')
  })

  it('serverDrop_FailsWaitingCallsWithTheReason', async () => {
    // Arrange
    const { socket, fake, events } = await connected()
    const call = socket.call(buildRequest('a', [], 1))

    // Act
    fake.drop(1011, 'server error')

    // Assert
    expect(await call).toMatchObject({ kind: 'failure', message: expect.stringMatching(/server error/) })
    expect(events.at(-1)).toEqual({ kind: 'state', state: 'closed', reason: 'server error' })
  })

  it('serverMessages_NotificationsUnmatchedAndMalformed_AreReported', async () => {
    // Arrange
    const { fake, events } = await connected()

    // Act
    fake.receive({ jsonrpc: '2.0', method: 'tick', params: { n: 1 } })
    fake.receive({ jsonrpc: '2.0', method: 'ask', id: 'srv-1' })
    fake.receive({ jsonrpc: '2.0', error: { code: -32700, message: 'Parse error' }, id: null })
    fake.receive('not json')

    // Assert
    const reported = events.filter((event) => event.kind !== 'state')
    expect(reported).toEqual([
      { kind: 'notification', message: { jsonrpc: '2.0', method: 'tick', params: { n: 1 } } },
      { kind: 'notification', message: { jsonrpc: '2.0', method: 'ask', id: 'srv-1' } },
      { kind: 'unmatched', message: { jsonrpc: '2.0', error: { code: -32700, message: 'Parse error' }, id: null } },
      { kind: 'malformed', text: 'not json' },
    ])
  })

  it('serverMessages_BatchResponse_AnswersEachCall', async () => {
    // Arrange
    const { socket, fake } = await connected()
    const first = socket.call(buildRequest('a', [], 1))
    const second = socket.call(buildRequest('b', [], 2))

    // Act
    fake.receive([
      { jsonrpc: '2.0', result: 'a', id: 1 },
      { jsonrpc: '2.0', result: 'b', id: 2 },
    ])

    // Assert
    expect(await first).toMatchObject({ result: 'a' })
    expect(await second).toMatchObject({ result: 'b' })
  })
})
