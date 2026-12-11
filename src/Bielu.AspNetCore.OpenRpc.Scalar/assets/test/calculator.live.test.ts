import { describe, expect, it } from 'vitest'
import { buildJsonRpcRequest as request } from '../src/helpers/request'
import { JsonRpcSocket, type SocketLike } from '../src/helpers/jsonrpc-transport'

/**
 * Calls the real JsonRpcCalculator example over a WebSocket. Skipped unless BIELU_OPENRPC_CALCULATOR_URL names
 * its socket (e.g. ws://localhost:5280/rpc, after `dotnet run` in src/examples/JsonRpcCalculator), so CI, which
 * does not start the example, skips it.
 */
const url = process.env.BIELU_OPENRPC_CALCULATOR_URL

describe.skipIf(!url)('JsonRpcCalculator over WebSocket', () => {
  const connect = async () => {
    const socket = new JsonRpcSocket(url!, { createSocket: (target) => new WebSocket(target) as unknown as SocketLike, timeoutMs: 5000 })
    await socket.connect()
    return socket
  }

  it('Calculator_AddDivideSummarizeAndDiscover_AnswerAsDocumented', async () => {
    // Arrange
    const socket = await connect()

    try {
      // Act
      const add = await socket.call(request('add', [{ name: 'a', value: 1 }, { name: 'b', value: 2 }], 'either', 1))
      const byPosition = await socket.call(request('subtract', [{ value: 5 }, { value: 3 }], 'by-position', 2))
      const divide = await socket.call(request('divide', [{ name: 'a', value: 1 }, { name: 'b', value: 0 }], 'either', 3))
      const summarize = await socket.call(request('summarize', [{ name: 'values', value: [1, 2, 4] }], 'by-name', 4))
      const discover = await socket.call(request('rpc.discover', [], 'either', 5))
      const notification = await socket.call(request('add', [{ value: 1 }, { value: 1 }], 'by-position', null))

      // Assert
      expect(add).toMatchObject({ kind: 'result', result: 3 })
      expect(byPosition).toMatchObject({ kind: 'result', result: 2 })
      expect(divide).toMatchObject({ kind: 'error', error: { code: 1, message: 'Division by zero.' } })
      expect(summarize).toMatchObject({ kind: 'result', result: { count: 3, min: 1, max: 4, mean: 2.33 } })
      expect(discover).toMatchObject({ kind: 'result', result: { openrpc: expect.any(String), info: { title: 'Calculator' } } })
      expect(notification.kind).toBe('sent')
    } finally {
      socket.close()
    }
  })
})
