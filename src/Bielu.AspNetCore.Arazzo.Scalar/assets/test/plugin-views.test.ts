// @vitest-environment happy-dom
import { installScalarPluginHook } from '@bielu/scalar-core'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { defineComponent } from 'vue'
import ArazzoDocument from '../src/components/ArazzoDocument.vue'
import { DOCUMENT_AUTHENTICATION_VIEW, WORKFLOW_ACTIONS_VIEW } from '../src/helpers/plugin-actions'
import { runProgressEvent, type RunProgress } from '../src/helpers/run-progress'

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
const mountView = async (plugins: unknown[], loaded: Record<string, unknown> = documents) => {
  wrapper = mount(ArazzoDocument, {
    attachTo: document.body,
    props: { document: arazzo, documentName: 'reports', documents: loaded, navigation: [{ id: 'reports/workflow/viewReport', title: 'View a report', kind: 'workflow', children: [{ id: 'reports/workflow/viewReport/step/open', title: 'open', kind: 'step' }] }], options: { plugins } },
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

  it('show each progress event of their own workflow, also when the plugin reuses its record', async () => {
    // Arrange
    const plugin = () => ({ name: 'other', extensions: [], views: { [WORKFLOW_ACTIONS_VIEW]: [{ component: 'test-action' }] } })
    const view = await mountView([plugin])
    const report = async (workflowId: string, steps: RunProgress['steps']) => {
      view.find('test-action').element.dispatchEvent(runProgressEvent({ workflowId, steps }))
      await flushPromises()
      return view.find('.ba-overview [data-node-id="open"]').attributes('data-run-status')
    }
    const steps: RunProgress['steps'] = { open: 'running' }

    // Act
    const first = await report('viewReport', steps)
    steps.open = 'failed'
    const changed = await report('viewReport', steps)
    const other = await report('signIn', { open: 'succeeded' })
    const cleared = await report('viewReport', {})

    // Assert
    expect([first, changed, other, cleared]).toEqual(['running', 'failed', 'failed', undefined])
  })

  it('have the progress they report in words on the overview, not only as a colour', async () => {
    // Arrange
    const plugin = () => ({ name: 'other', extensions: [], views: { [WORKFLOW_ACTIONS_VIEW]: [{ component: 'test-action' }] } })
    const view = await mountView([plugin])
    const step = () => view.find('.ba-overview [data-node-id="open"]')
    const before = step().attributes('aria-label')

    // Act
    view.find('test-action').element.dispatchEvent(runProgressEvent({ workflowId: 'viewReport', steps: { open: 'skipped' } }))
    await flushPromises()

    // Assert
    expect(before).toMatch(/^Go to step /)
    expect(step().attributes('aria-label')).toBe(`${before}, skipped`)
    expect(step().find('title').text()).toContain('Run: skipped')
  })

  it('come from the instance Scalar initialised, in both slots', async () => {
    // Arrange: a plugin that knows something only since `onInit`, on a page with the hook the bundles install.
    let created = 0
    const plugin = Object.assign(
      () => {
        const props: Record<string, unknown> = { 'data-instance': ++created }
        return {
          name: 'other',
          extensions: [],
          hooks: { onInit: () => void (props['data-ready'] = 'yes') },
          views: { [WORKFLOW_ACTIONS_VIEW]: [{ component: 'test-action', props }], [DOCUMENT_AUTHENTICATION_VIEW]: [{ component: 'test-auth', props }] },
        }
      },
      { pluginName: 'other' },
    )
    const configurations: { plugins: (() => { name: string; hooks?: { onInit?: () => void } })[] }[] = []
    const page = window as unknown as { Scalar?: { createApiReference: (element: unknown, config: unknown) => void } }
    page.Scalar = { createApiReference: (_, config) => void configurations.push(config as never) }
    installScalarPluginHook({ pluginName: 'hooked', wrappedFlag: '__hooked' }, () => () => ({ name: 'hooked', extensions: [] }))
    installScalarPluginHook({ pluginName: 'other', wrappedFlag: '__other' }, () => () => ({ name: 'other', extensions: [] }))

    // Act: Scalar creates the plugins of two references and calls their hooks.
    page.Scalar!.createApiReference('#one', { plugins: [plugin] })
    page.Scalar!.createApiReference('#two', { plugins: [plugin] })
    const names = configurations.map(({ plugins }) => plugins.map((create) => create()).map((instance) => (instance.hooks?.onInit?.(), instance.name)))
    const view = await mountView(configurations[0]!.plugins)
    delete page.Scalar

    // Assert
    expect(names).toEqual([['other', 'hooked'], ['other', 'hooked']])
    expect(view.find('test-action').attributes()).toMatchObject({ 'data-instance': '1', 'data-ready': 'yes' })
    expect(view.find('test-auth').attributes()).toMatchObject({ 'data-instance': '1', 'data-ready': 'yes' })
    expect(created).toBe(2)
  })

  it('are of a plugin the page added itself only once, however its factory carries its name', () => {
    // Arrange: names an object spread or `Object.assign` would lose.
    const create = () => ({ name: 'other', extensions: [] })
    const hidden = Object.defineProperty(() => create(), 'pluginName', { value: 'other', enumerable: false })
    const inherited = Object.setPrototypeOf(() => create(), Object.assign(() => undefined, { pluginName: 'other' }))
    const configurations: { plugins: unknown[] }[] = []
    const page = window as unknown as { Scalar?: { createApiReference: (element: unknown, config: unknown) => void } }
    page.Scalar = { createApiReference: (_, config) => void configurations.push(config as never) }
    installScalarPluginHook({ pluginName: 'other', wrappedFlag: '__other' }, () => create)
    installScalarPluginHook({ pluginName: 'unrelated', wrappedFlag: '__unrelated' }, () => () => ({ name: 'unrelated', extensions: [] }))

    // Act: the unrelated hook, installed last, is the first to see the configuration.
    page.Scalar!.createApiReference('#one', { plugins: [hidden] })
    page.Scalar!.createApiReference('#two', { plugins: [inherited] })
    delete page.Scalar

    // Assert: the page's own and the unrelated one.
    expect(configurations.map(({ plugins }) => plugins.length)).toEqual([2, 2])
  })

  it('get the source documents that loaded while the view was being set up', async () => {
    // Arrange: Scalar adds them to the same object, here between the view's setup and its mount.
    const loading: Record<string, unknown> = {}
    const Action = defineComponent({
      props: ['documents'],
      setup: (props) => {
        loading.shop = documents.shop
        return () => Object.keys(props.documents).join()
      },
    })
    const plugin = () => ({ name: 'other', extensions: [], views: { [WORKFLOW_ACTIONS_VIEW]: [{ component: Action }] } })

    // Act
    const view = await mountView([plugin], loading)

    // Assert
    expect(view.find('.ba-workflow-actions').text()).toContain('shop')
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
