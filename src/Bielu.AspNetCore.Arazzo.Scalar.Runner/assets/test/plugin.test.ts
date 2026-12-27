// @vitest-environment happy-dom
import { registerConsoleElement } from '@bielu/scalar-core'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, resolveDynamicComponent } from 'vue'
import ArazzoDocument from '../../../Bielu.AspNetCore.Arazzo.Scalar/assets/src/components/ArazzoDocument.vue'
import { WORKFLOW_ACTIONS_VIEW } from '@bielu/scalar-arazzo/helpers/plugin-actions'
import ArazzoRunner from '../src/ArazzoRunner.vue'
import { createArazzoRunnerPlugin, RUNNER_ELEMENT_SPEC } from '../src/plugin'

const workflow = {
  workflowId: 'viewReport',
  summary: 'View a report',
  inputs: { type: 'object', properties: { userName: { type: 'string', default: 'demo' }, password: { type: 'string', format: 'password', default: 'secret' } } },
  steps: [
    {
      stepId: 'signIn',
      operationId: 'signIn',
      requestBody: { payload: { userName: '$inputs.userName', password: '$inputs.password' } },
      successCriteria: [{ condition: '$statusCode == 200' }],
      outputs: { token: '$response.body#/accessToken' },
    },
    { stepId: 'open', operationId: 'openPage', parameters: [{ name: 'Authorization', in: 'header', value: 'Bearer {$steps.signIn.outputs.token}' }] },
  ],
  outputs: { token: '$steps.signIn.outputs.token' },
}
const arazzo = { arazzo: '1.1.0', info: { title: 'Reports' }, sourceDescriptions: [{ name: 'shop', url: '/openapi.json', type: 'openapi' }], workflows: [workflow] }
const documents = {
  shop: {
    openapi: '3.1.0',
    'x-scalar-original-source-url': '/openapi.json',
    paths: { '/sign-in': { post: { operationId: 'signIn' } }, '/page': { get: { operationId: 'openPage' } } },
  },
}
const context = { document: arazzo, documents, entry: { id: 'viewReport', title: 'View a report', kind: 'workflow' }, workflow, eventBus: undefined, options: {} }

const fetchMock = vi.fn()
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })

beforeAll(() => registerConsoleElement(RUNNER_ELEMENT_SPEC, ArazzoRunner))
beforeEach(() => {
  localStorage.clear()
  vi.stubGlobal('fetch', fetchMock)
  fetchMock.mockReset()
  fetchMock.mockImplementation(async (url: string) => (String(url).endsWith('/sign-in') ? json({ accessToken: 't0k3n' }) : json({ ok: true })))
})

let wrapper: VueWrapper | undefined
afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
  document.body.innerHTML = ''
  vi.unstubAllGlobals()
})

/** Opens the runner found in `root`, runs the workflow, and waits for it to end. */
const run = async (root: ParentNode) => {
  root.querySelector<HTMLButtonElement>('bielu-arazzo-runner .bar-open')!.click()
  await flushPromises()
  document.querySelector<HTMLButtonElement>('.bar-run')!.click()
  await vi.waitFor(() => expect(document.querySelector('[data-run-status]')?.getAttribute('data-run-status')).not.toMatch(/idle|running/))
  await flushPromises()
}
const statuses = () => [...document.querySelectorAll('.bar-step')].map((step) => `${step.getAttribute('data-step')} ${step.getAttribute('data-status')}`)

describe('the runner plugin', () => {
  it('only contributes views, as custom elements any host can render', () => {
    // Act
    const plugin = createArazzoRunnerPlugin({ brokerPath: '/bridge' })()

    // Assert
    expect(plugin).toMatchObject({ name: 'bielu-arazzo-runner', extensions: [], views: { 'arazzo.workflow.actions': [{ component: 'bielu-arazzo-runner', props: { brokerPath: '/bridge' } }], 'arazzo.document.authentication': [{ component: 'bielu-arazzo-authentication' }] } })
  })

  it('does not depend on the components of the document view', () => {
    // Arrange
    const sources = (import.meta as unknown as { glob: (pattern: string, options: object) => Record<string, string> }).glob('../src/*.{ts,vue}', { query: '?raw', import: 'default', eager: true })

    // Act
    const imports = Object.values(sources).flatMap((source) => source.match(/from '[^']+'/g) ?? [])

    // Assert
    expect(imports.length).toBeGreaterThan(5)
    expect(imports.filter((path) => /components\/Arazzo|expression-scope|diagnostics-scope/.test(path))).toEqual([])
  })

  it('runs a workflow as a bare element, with no Arazzo view on the page', async () => {
    // Arrange
    const element = Object.assign(document.createElement('bielu-arazzo-runner'), context)
    document.body.append(element)
    await flushPromises()

    // Act
    await run(document)

    // Assert
    expect(statuses()).toEqual(['signIn succeeded', 'open succeeded'])
    expect(document.querySelector('.bar-summary')!.textContent).toBe('Completed')
    expect(JSON.parse(fetchMock.mock.calls[0]![1].body)).toEqual({ userName: 'demo', password: 'secret' })
    expect(fetchMock.mock.calls[1]![1].headers).toMatchObject({ Authorization: 'Bearer t0k3n' })
  })

  it('runs in a header Scalar renders, given the props of scalar/scalar#11558 and the documents', async () => {
    // Arrange: what RenderPluginActions.vue does with a plugin's action views.
    const actions = createArazzoRunnerPlugin()().views[WORKFLOW_ACTIONS_VIEW]!
    const CoreHeader = defineComponent(() => () => actions.map((action) => h(resolveDynamicComponent(action.component) as string, { ...context, ...action.props })))
    wrapper = mount(CoreHeader, { attachTo: document.body })
    await flushPromises()

    // Act
    await run(document)

    // Assert
    expect(statuses()).toEqual(['signIn succeeded', 'open succeeded'])
  })

  it('never shows the password or the token of the Authorization header', async () => {
    // Arrange
    document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context))
    await flushPromises()
    await run(document)

    // Act
    document.querySelectorAll<HTMLButtonElement>('.bar-step-toggle').forEach((toggle) => toggle.click())
    await flushPromises()

    // Assert
    const details = [...document.querySelectorAll('.bar-details')].map((entry) => entry.textContent).join('\n')
    expect(details).toContain('••••••')
    expect(details).not.toContain('"password": "secret"')
    expect(details).not.toContain('Bearer t0k3n')
  })

  it('fills in a new UUID for every run, unless one was typed', async () => {
    // Arrange
    const inputs = { type: 'object', properties: { visitId: { type: 'string', format: 'uuid' }, fixed: { type: 'string', format: 'uuid', default: 'f' } } }
    const workflow = { ...context.workflow, inputs }
    document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { workflow, document: { ...arazzo, workflows: [workflow] } }))
    await flushPromises()
    const field = (name: string) => document.querySelector<HTMLInputElement>(`input[data-input="${name}"], [data-input="${name}"] input`)!
    const used: string[] = []

    // Act
    for (const typed of [undefined, undefined, 'mine', undefined]) {
      if (typed) {
        field('visitId').value = typed
        field('visitId').dispatchEvent(new Event('input', { bubbles: true }))
        await flushPromises()
      }
      await run(document)
      used.push(field('visitId').value)
    }

    // Assert
    expect(used[0]).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/)
    expect(used[1]).toMatch(/^[0-9a-f-]{36}$/)
    expect(used[1]).not.toBe(used[0])
    expect(used.slice(2)).toEqual(['mine', 'mine'])
    expect(field('fixed').value).toBe('f')
  })

  it('offers nothing where the page hides Test Request', async () => {
    // Act
    document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { options: { hideTestRequestButton: true } }))
    await flushPromises()

    // Assert
    expect(document.querySelector('.bar-open')).toBeNull()
  })
})

describe('the Arazzo view', () => {
  const mountView = (plugins: unknown[]) => {
    wrapper = mount(ArazzoDocument, {
      attachTo: document.body,
      props: {
        document: arazzo,
        documentName: 'reports',
        documents,
        navigation: [{ id: 'reports/workflow/viewReport', title: 'View a report', kind: 'workflow', children: [] }],
        options: { plugins },
      },
    })
    return wrapper
  }

  it('renders the header actions of the plugins in the Scalar configuration, and shows the progress of a run', async () => {
    // Arrange
    const view = mountView([createArazzoRunnerPlugin()])
    await flushPromises()
    fetchMock.mockImplementation(async (url: string) => (String(url).endsWith('/sign-in') ? json({ accessToken: 't0k3n' }) : json({}, 500)))

    // Act
    await run(view.element as HTMLElement)

    // Assert
    expect(view.find('.ba-overview [data-node-id="signIn"]').attributes('data-run-status')).toBe('succeeded')
    expect(view.find('.ba-overview [data-node-id="open"]').attributes('data-run-status')).toBe('failed')
  })
})
