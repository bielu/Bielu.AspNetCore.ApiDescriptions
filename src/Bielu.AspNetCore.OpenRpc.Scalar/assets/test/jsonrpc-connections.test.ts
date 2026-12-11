import { afterEach, describe, expect, it } from 'vitest'
import { closeAllConnections, nextRequestId, sharedConnection } from '../src/helpers/jsonrpc-connections'
import { appendLog, clipLogText, type ConsoleLogEntry } from '../src/helpers/jsonrpc-log'
import type { SocketEvent } from '../src/helpers/jsonrpc-transport'
import { fakeSockets } from './support/fake-socket'

afterEach(() => closeAllConnections())

describe('sharedConnection', () => {
  it('sharedConnection_SameUrl_IsOneSocket', () => {
    // Act / Assert
    expect(sharedConnection('ws://a')).toBe(sharedConnection('ws://a'))
    expect(sharedConnection('ws://a')).not.toBe(sharedConnection('ws://b'))
  })

  it('sharedConnection_TracksStateAndNotifiesSubscribersUntilTheyLeave', async () => {
    // Arrange
    const { sockets, createSocket } = fakeSockets()
    const connection = sharedConnection('ws://c', createSocket)
    const seen: SocketEvent[] = []
    const stop = connection.subscribe((event) => seen.push(event))

    // Act
    const connecting = connection.socket.connect()
    sockets[0]!.open()
    await connecting
    const openState = connection.state.value
    stop()
    sockets[0]!.drop(1001, 'going away')

    // Assert
    expect(openState).toBe('open')
    expect(connection.state.value).toBe('closed')
    expect(connection.reason.value).toBe('going away')
    expect(seen.map((event) => event.kind === 'state' && event.state)).toEqual(['connecting', 'open'])
  })

  it('closeAllConnections_ForgetsTheSockets', () => {
    // Arrange
    const before = sharedConnection('ws://d')

    // Act
    closeAllConnections()

    // Assert
    expect(sharedConnection('ws://d')).not.toBe(before)
  })

  it('nextRequestId_IsUniqueAndIncreasing', () => {
    // Act
    const first = nextRequestId()
    const second = nextRequestId()

    // Assert
    expect(second).toBeGreaterThan(first)
  })
})

describe('appendLog', () => {
  it('appendLog_AddsNewestFirstAndDropsTheOldestPastTheLimit', () => {
    // Arrange
    const entries: ConsoleLogEntry[] = []

    // Act
    appendLog(entries, 'out', 'one', new Date(0), 2)
    appendLog(entries, 'in', 'two', new Date(0), 2)
    appendLog(entries, 'note', 'three', new Date(0), 2)

    // Assert
    expect(entries.map((entry) => [entry.dir, entry.text])).toEqual([
      ['note', 'three'],
      ['in', 'two'],
    ])
    expect(entries[0]!.time).toBe(new Date(0).toLocaleTimeString())
  })
})

describe('clipLogText', () => {
  it('clipLogText_LongText_IsCutWithACount', () => {
    // Act / Assert
    expect(clipLogText('abcdef', 4)).toBe('abcd … (2 more characters)')
    expect(clipLogText('abcd', 4)).toBe('abcd')
  })
})
