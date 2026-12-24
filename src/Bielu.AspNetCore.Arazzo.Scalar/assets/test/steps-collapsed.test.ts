// @vitest-environment happy-dom
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import ArazzoDocument from '../src/components/ArazzoDocument.vue'
import { traverseArazzoDocument } from '../src/helpers/navigation'
import type { ArazzoDocument as Document } from '../src/types'

const document: Document = {
  arazzo: '1.1.0',
  info: { title: 'Banks', version: '1.0.0' },
  sourceDescriptions: [{ name: 'bank', url: '/openapi.json', type: 'openapi' }],
  workflows: [
    {
      workflowId: 'update',
      steps: [
        { stepId: 'list', description: 'List the banks.', operationId: 'GetAllBanks' },
        { stepId: 'get', description: 'Get one bank.', operationId: 'GetBank' },
      ],
    },
  ],
}

const listId = 'doc/workflow/update/step/list'
const getId = 'doc/workflow/update/step/get'

describe('the steps of a workflow', () => {
  let wrapper: VueWrapper | undefined

  afterEach(() => {
    wrapper?.unmount()
    wrapper = undefined
    window.location.hash = ''
  })

  const render = async () => {
    wrapper = mount(ArazzoDocument, {
      attachTo: globalThis.document.body,
      props: {
        document,
        documentName: 'doc',
        documents: {},
        navigation: traverseArazzoDocument({ documentId: 'doc', document: document as unknown as Record<string, unknown> }),
      },
    })
    await flushPromises()
    return wrapper
  }

  const closed = (view: VueWrapper, id: string) => view.find(`[id="${id}"]`).classes().includes('ba-step-closed')

  it('start collapsed, with the button offering to expand them', async () => {
    // Act
    const view = await render()

    // Assert
    expect(closed(view, listId)).toBe(true)
    expect(closed(view, getId)).toBe(true)
    expect(view.find('.ba-workflow-actions button').text()).toBe('Expand steps')
  })

  it('all open with "Expand steps" and fold again with "Collapse steps"', async () => {
    // Arrange
    const view = await render()
    const button = view.find('.ba-workflow-actions button')

    // Act
    await button.trigger('click')

    // Assert
    expect(closed(view, listId)).toBe(false)
    expect(closed(view, getId)).toBe(false)
    expect(button.text()).toBe('Collapse steps')

    // Act
    await button.trigger('click')

    // Assert
    expect(closed(view, listId)).toBe(true)
    expect(button.text()).toBe('Expand steps')
  })

  it('open one at a time with the chevron', async () => {
    // Arrange
    const view = await render()

    // Act
    await view.find(`[id="${getId}"] .ba-step-toggle`).trigger('click')

    // Assert
    expect(closed(view, getId)).toBe(false)
    expect(closed(view, listId)).toBe(true)
  })

  it('open the step a page is opened on, and only that one', async () => {
    // Arrange
    window.location.hash = `#${getId}`

    // Act
    const view = await render()

    // Assert
    expect(closed(view, getId)).toBe(false)
    expect(closed(view, listId)).toBe(true)
  })
})
