// @vitest-environment happy-dom
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import ArazzoDocument from '../src/components/ArazzoDocument.vue'
import { DOCUMENT_AUTHENTICATION_VIEW, WORKFLOW_ACTIONS_VIEW } from '../src/helpers/plugin-actions'
import { runProgressEvent } from '../src/helpers/run-progress'

const arazzo = {
  arazzo: '1.1.0',
  info: { title: 'Reports' },
  sourceDescriptions: [{ name: 'shop', url: '/openapi.json', type: 'openapi' }],
  workflows: [{ workflowId: 'viewReport', summary: 'View a report', steps: [{ stepId: 'open', operationId: 'openPage' }] }],
}
const documents = { shop: { openapi: '3.1.0', 'x-scalar-original-source-url': '/openapi.json', paths: { '/page': { get: { operationId: 'openPage' } } } } }

let wrapper: VueWrapper | undefined
afterEach(() => {
  wrapper?.unmount()
  vi.restoreAllMocks()
})
const mountView = async (plugins: unknown[]) => {
  wrapper = mount(ArazzoDocument, {
    attachTo: document.body,
    props: { document: arazzo, documentName: 'reports', documents, navigation: [{ id: 'reports/workflow/viewReport', title: 'View a report', kind: 'workflow', children: [] }], options: { plugins } },
  })
  await flushPromises()
  return wrapper
}

describe('the views plugins contribute', () => {
  it('are rendered with what they are about, and the overview shows the progress they report', async () => {
    // Arrange
    const plugin = () => ({ name: 'other', extensions: [], views: { [WORKFLOW_ACTIONS_VIEW]: [{ component: 'test-action' }], [DOCUMENT_AUTHENTICATION_VIEW]: [{ component: 'test-auth' }] } })

    // Act
    const view = await mountView([plugin])
    const action = view.find('.ba-workflow-actions test-action')
    action.element.dispatchEvent(runProgressEvent({ workflowId: 'viewReport', steps: { open: 'running' } }))
    await flushPromises()

    // Assert
    expect(action.exists()).toBe(true)
    expect(view.findAll('test-auth')).toHaveLength(1)
    expect(view.find('.ba-overview [data-node-id="open"]').attributes('data-run-status')).toBe('running')
  })

  it('are absent without such a plugin, and one that throws does no harm', async () => {
    // Arrange
    vi.spyOn(console, 'error').mockImplementation(() => undefined)
    const failing = () => {
      throw new Error('broken')
    }

    // Act
    const view = await mountView([failing, () => ({ name: 'other', extensions: [] })])

    // Assert
    expect(view.find('test-action, test-auth, bielu-arazzo-runner, .ba-authentication').exists()).toBe(false)
    expect(view.find('.ba-workflow-title').text()).toBe('View a report')
  })
})
