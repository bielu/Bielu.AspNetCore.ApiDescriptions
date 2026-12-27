import { createConsolePlugin, OPERATION_ACTIONS_VIEW, operationKey, operationKeyOf } from '@bielu/scalar-core'
import { describe, expect, it } from 'vitest'

// The console plugins share this through @bielu/scalar-core, which has no test setup of its own.
describe('operationKeyOf', () => {
  it('matches an operation to the navigation entry Scalar gives it', () => {
    // Act + Assert
    expect(operationKeyOf('chat/channel/chathub/operation/chathub-joinroom-receive')).toBe(operationKey('chat', 'ChatHub_JoinRoom_Receive'))
    expect(operationKeyOf('chat/tag/rooms/channel/chathub/operation/join')).toBe('chat/join')
  })

  it.each(['chat/channel/chathub', 'chat/channel/chathub/operation/join/message/x', '', undefined])('has none for %s', (id) => {
    // Act + Assert
    expect(operationKeyOf(id)).toBeNull()
  })
})

describe('createConsolePlugin', () => {
  const spec = { pluginName: 'test', elementTag: 'x-console', sidebarLabel: 'Test' }

  it("adds a console's operation button to the operations' view, and nothing for a console without one", () => {
    // Act
    const withButton = createConsolePlugin({ ...spec, operationActionTag: 'x-request' })()
    const without = createConsolePlugin(spec)()

    // Assert
    expect(withButton.views?.[OPERATION_ACTIONS_VIEW]).toEqual([{ component: 'x-request' }])
    expect(without.views).not.toHaveProperty(OPERATION_ACTIONS_VIEW)
  })
})
