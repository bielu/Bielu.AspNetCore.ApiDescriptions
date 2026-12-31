// @vitest-environment happy-dom
import { registerConsoleElement } from '@bielu/scalar-core'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, render, resolveDynamicComponent } from 'vue'
import ArazzoDocument from '../../../Bielu.AspNetCore.Arazzo.Scalar/assets/src/components/ArazzoDocument.vue'
import { WORKFLOW_ACTIONS_VIEW } from '@bielu/scalar-arazzo/helpers/plugin-actions'
import ArazzoRunner from '../src/ArazzoRunner.vue'
import RunStep from '../src/RunStep.vue'
import { maskUrl, maskValue } from '../src/secrets'
import { workflowAuth } from '../src/workflow-auth'
import { createArazzoRunnerPlugin, optionsFromModuleUrl, optionsFromPage, RUNNER_ELEMENT_SPEC } from '../src/plugin'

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
/** An input's field: a text input while it hides a password, Scalar's editable line otherwise. */
const field = (name: string) => document.querySelector<HTMLElement>(`input[data-input="${name}"], [data-input="${name}"] [contenteditable]`)!
const valueOf = (name: string) => (field(name) as HTMLInputElement).value ?? field(name).textContent
const type = async (name: string, text: string) => {
  const target = field(name)
  if (target instanceof HTMLInputElement) {
    target.value = text
  } else {
    target.textContent = text
  }
  target.dispatchEvent(new Event('input', { bubbles: true }))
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

  it.each([
    ['', {}],
    ['?v=2&brokerPath=http%3A%2F%2Fapp.test%2Fbroker&askExtension=x-question&ignoreProxy=true#top', { brokerPath: 'http://app.test/broker', askExtension: 'x-question', ignoreProxy: true }],
    ['?brokerPath=&askExtension=question&ignoreProxy=false', {}],
  ])('reads its options from the URL of its module: %s', (query, expected) => {
    // Act + Assert
    expect(optionsFromModuleUrl(`https://cdn.test/scalar-plugin.mjs${query}`)).toEqual(expected)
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

  it.each([
    ['edited', { type: 'object', properties: workflow.inputs.properties }, () => type('password', 'replacement')],
    ['reset by another schema', { type: 'object', properties: workflow.inputs.properties }, async (element: HTMLElement) => {
      const changed = { ...workflow, inputs: { type: 'object', properties: { ...workflow.inputs.properties, password: { type: 'string', format: 'password', default: 'other' } } } }
      Object.assign(element, { workflow: changed, document: { ...arazzo, workflows: [changed] } })
      await flushPromises()
    }],
    // An input that holds a list has them all edited as JSON.
    ['edited as JSON', { type: 'object', properties: { ...workflow.inputs.properties, items: { type: 'array', items: { type: 'string' } } } }, async () => {
      const editor = document.querySelector<HTMLTextAreaElement>('.bielu-arazzo-runner-modal textarea')!
      editor.value = '{ "password": "replacement" }'
      editor.dispatchEvent(new Event('input', { bubbles: true }))
      await flushPromises()
    }],
  ])('keeps the password of the last run hidden when it is %s', async (_, inputs, change) => {
    // Arrange
    const filled = { ...workflow, inputs }
    const element = Object.assign(document.createElement('bielu-arazzo-runner'), context, { workflow: filled, document: { ...arazzo, workflows: [filled] } })
    document.body.append(element)
    await flushPromises()
    await run(document)
    document.querySelector<HTMLButtonElement>('.bar-step-toggle')!.click()
    await flushPromises()
    const details = () => document.querySelector('.bar-details')!.textContent
    const before = details()

    // Act
    await change(element)

    // Assert
    expect(JSON.parse(fetchMock.mock.calls[0]![1].body).password).toBe('secret')
    expect(before).toContain('"password": "••••••"')
    expect(details()).toBe(before)
  })

  it('hides passwords in objects and lists, and in the URL of a request', async () => {
    // Arrange
    const secret = { type: 'string', format: 'password' }
    const nested = {
      ...workflow,
      inputs: { type: 'object', properties: { credentials: { type: 'object', properties: { password: { ...secret, default: 'n&sted 1' } } }, codes: { type: 'array', items: secret, default: ['c0de'] } } },
      steps: [
        {
          stepId: 'signIn',
          operationId: 'signIn',
          parameters: [{ name: 'pw', in: 'query', value: '$inputs.credentials.password' }, { name: 'page', in: 'query', value: 2 }],
          requestBody: { payload: { credentials: '$inputs.credentials', codes: '$inputs.codes' } },
        },
      ],
      outputs: {},
    }
    document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { workflow: nested, document: { ...arazzo, workflows: [nested] } }))
    await flushPromises()
    document.querySelector<HTMLButtonElement>('.bar-open')!.click()
    await flushPromises()
    const area = document.querySelector<HTMLTextAreaElement>('.bielu-arazzo-runner-modal textarea')!
    area.value = '{ "credentials": { "password": "n&sted 1" }, "codes": ["c0de"] }'
    area.dispatchEvent(new Event('input', { bubbles: true }))
    await flushPromises()

    // Act
    await run(document)
    document.querySelector<HTMLButtonElement>('.bar-step-toggle')!.click()
    await flushPromises()

    // Assert
    const [url, init] = fetchMock.mock.calls[0]!
    expect(new URL(url).searchParams.get('pw')).toBe('n&sted 1')
    expect(JSON.parse(init.body)).toEqual({ credentials: { password: 'n&sted 1' }, codes: ['c0de'] })
    const details = document.querySelector('.bar-details')!.textContent
    expect(details).toContain('/sign-in?pw=••••••&page=2')
    expect(details).toContain('"password": "••••••"')
    expect(details).not.toMatch(/sted|c0de/)
  })

  it('hides a password that is sent under another name, inside a text, or repeated by the server', async () => {
    // Arrange
    fetchMock.mockImplementation(async () => json({ echo: 'You sent hunter22' }, 400))
    const renamed = {
      ...workflow,
      inputs: { type: 'object', properties: { pin: { type: 'string', format: 'password', default: 'hunter22' } } },
      steps: [
        { stepId: 'signIn', operationId: 'signIn', requestBody: { payload: { code: '$inputs.pin', note: 'code={$inputs.pin}' } }, successCriteria: [{ condition: '$statusCode == 400' }] },
      ],
      outputs: { pin: 'It was {$inputs.pin}' },
    }
    document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { workflow: renamed, document: { ...arazzo, workflows: [renamed] } }))
    await flushPromises()

    // Act
    await run(document)
    document.querySelector<HTMLButtonElement>('.bar-step-toggle')!.click()
    await flushPromises()

    // Assert
    expect(JSON.parse(fetchMock.mock.calls[0]![1].body)).toEqual({ code: 'hunter22', note: 'code=hunter22' })
    const shown = document.querySelector('.bar-progress-list')!.textContent
    expect(shown).toContain('"code": "••••••"')
    expect(shown).toContain('"note": "code=••••••"')
    expect(shown).toContain('You sent ••••••')
    expect(shown).toContain('It was ••••••')
    expect(shown).not.toContain('hunter22')
  })

  it('hides a password in what a step waits for and in why it failed', async () => {
    // Arrange
    const criteria = [{ condition: '$statusCode == 200', met: false, error: 'hunter22 is no number' }]
    const step = { path: 'a', workflowId: 'main', stepId: 'a', depth: 0, kind: undefined, label: 'a', status: 'waiting' as const, activity: 'Waiting for hunter22', attempt: 1, criteria, missing: [], error: 'No hunter22' }

    // Act
    wrapper = mount(RunStep, { props: { step, now: 0, mask: (value: unknown) => maskValue(value, ['hunter22']), maskUrl: (url: string) => maskUrl(url, ['hunter22']) } })
    await wrapper.get('.bar-step-toggle').trigger('click')

    // Assert
    expect(wrapper.text()).toContain('Waiting for ••••••')
    expect(wrapper.text()).toContain('No ••••••')
    expect(wrapper.text()).toContain('(•••••• is no number)')
    expect(wrapper.text()).not.toContain('hunter22')
  })

  it('fills in a new UUID for every run, unless one was typed', async () => {
    // Arrange
    const inputs = { type: 'object', properties: { visitId: { type: 'string', format: 'uuid' }, fixed: { type: 'string', format: 'uuid', default: 'f' } } }
    const workflow = { ...context.workflow, inputs }
    document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { workflow, document: { ...arazzo, workflows: [workflow] } }))
    await flushPromises()
    const used: string[] = []

    // Act
    for (const typed of [undefined, undefined, 'mine', undefined]) {
      if (typed) {
        await type('visitId', typed)
      }
      await run(document)
      used.push(valueOf('visitId')!)
    }

    // Assert
    expect(used[0]).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/)
    expect(used[1]).toMatch(/^[0-9a-f-]{36}$/)
    expect(used[1]).not.toBe(used[0])
    expect(used.slice(2)).toEqual(['mine', 'mine'])
    expect(valueOf('fixed')).toBe('f')
  })

  it('fills in a new UUID for every run in inputs edited as JSON as well, unless one was typed or removed', async () => {
    // Arrange: the list has them all edited as JSON.
    const inputs = { type: 'object', properties: { visitId: { type: 'string', format: 'uuid' }, items: { type: 'array', items: { type: 'string' } } } }
    const asJson = { ...workflow, inputs, steps: [{ stepId: 'signIn', operationId: 'signIn', requestBody: { payload: { visitId: '$inputs.visitId', items: '$inputs.items' } } }], outputs: {} }
    document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { workflow: asJson, document: { ...arazzo, workflows: [asJson] } }))
    await flushPromises()
    const edit = async (text: string) => {
      const editor = document.querySelector<HTMLTextAreaElement>('.bielu-arazzo-runner-modal textarea')!
      editor.value = text
      editor.dispatchEvent(new Event('input', { bubbles: true }))
      await flushPromises()
    }
    const shown = () => document.querySelector<HTMLTextAreaElement>('.bielu-arazzo-runner-modal textarea')!.value
    const sent = () => fetchMock.mock.calls.map(([, init]) => JSON.parse(init.body))

    // Act
    await run(document)
    // One that isn't JSON doesn't start a run, nor use up the UUID.
    const first = shown()
    await edit('{')
    document.querySelector<HTMLButtonElement>('.bar-run')!.click()
    await flushPromises()
    await edit(first.replace(/"items": \[[^\]]*\]/, '"items": ["typed"]'))
    await run(document)
    const second = shown()
    await edit('{ "visitId": "mine" }')
    await run(document)
    const typed = shown()
    await edit('{}')
    await run(document)

    // Assert
    const uuid = /^[0-9a-f-]{36}$/
    expect(sent()).toHaveLength(4)
    expect(sent()[0].visitId).toMatch(uuid)
    expect(sent()[1]).toEqual({ visitId: expect.stringMatching(uuid), items: ['typed'] })
    expect(sent()[1].visitId).not.toBe(sent()[0].visitId)
    expect(second).toContain(sent()[1].visitId)
    expect(sent()[2].visitId).toBe('mine')
    expect(typed).toBe('{ "visitId": "mine" }')
    expect(sent()[3].visitId).toBeUndefined()
  })

  describe('with inputs of every kind', () => {
    const inputs = {
      type: 'object',
      required: ['name'],
      properties: { name: { type: 'string', default: 'a' }, count: { type: 'integer', default: 1 }, fast: { type: 'boolean', default: true }, note: { type: 'string', default: 'n' }, region: { type: 'string', enum: ['eu', 'us'] } },
    }
    const open = async () => {
      const current = { ...workflow, inputs, steps: [{ stepId: 'signIn', operationId: 'signIn', requestBody: { payload: { name: '$inputs.name', count: '$inputs.count', fast: '$inputs.fast', note: '$inputs.note', region: '$inputs.region' } } }], outputs: {} }
      document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { workflow: current, document: { ...arazzo, workflows: [current] } }))
      await flushPromises()
      document.querySelector<HTMLButtonElement>('.bar-open')!.click()
      await flushPromises()
    }
    const sent = () => JSON.parse(fetchMock.mock.calls.at(-1)![1].body)

    it('sends what was typed as the type the schema says', async () => {
      // Arrange
      await open()

      // Act
      await type('count', '1.50')
      const shown = valueOf('count')
      await run(document)

      // Assert
      expect(shown).toBe('1.50')
      expect(sent()).toEqual({ name: 'a', count: 1.5, fast: true, note: 'n', region: 'eu' })
    })

    it('leaves out a number or a choice that is empty, but not a text', async () => {
      // Arrange
      await open()

      // Act
      await type('count', '')
      await type('note', '')
      const region = document.querySelector('input[aria-label="Include region"]')!.closest('tr')!
      ;[...region.querySelectorAll('button')].find((button) => /clear/i.test(button.textContent + (button.getAttribute('aria-label') ?? '')))!.click()
      await flushPromises()
      await run(document)

      // Assert
      expect(sent()).toEqual({ name: 'a', fast: true, note: '' })
    })

    it('leaves out an optional input that is not ticked, and never a required one', async () => {
      // Arrange
      await open()
      const box = (name: string) => document.querySelector<HTMLInputElement>(`input[aria-label="Include ${name}"]`)!

      // Act
      box('note').click()
      await flushPromises()
      await run(document)

      // Assert
      expect(box('name').disabled).toBe(true)
      expect(box('note').checked).toBe(false)
      expect(sent()).not.toHaveProperty('note')
    })

    it('offers a boolean as a list, and sends what was chosen as one', async () => {
      // Arrange
      await open()
      const button = [...document.querySelectorAll<HTMLButtonElement>('.bar-inputs button')].find((entry) => entry.textContent?.trim() === 'true')!

      // Act
      button.click()
      await flushPromises()
      const option = await vi.waitFor(() => [...document.querySelectorAll<HTMLElement>('.bielu-arazzo-runner-modal [role^="menuitem"], .bielu-arazzo-runner-modal [role="option"]')].find((entry) => entry.textContent?.trim() === 'false') ?? expect.fail('no list'))
      option.click()
      await flushPromises()
      await run(document)

      // Assert
      expect(sent().fast).toBe(false)
    })

    it('runs on Enter in a field', async () => {
      // Arrange
      await open()

      // Act
      field('name').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }))

      // Assert
      await vi.waitFor(() => expect(statuses()).toEqual(['signIn succeeded']))
    })
  })

  describe('asks the reader during the run', () => {
    const review = (properties: object, required: string[] = []) => ({
      ...workflow,
      inputs: { type: 'object', properties: { ...workflow.inputs.properties, ...properties }, required },
      steps: [
        { ...workflow.steps[0]!, 'x-ask': { message: 'What now, {$inputs.userName}?', inputs: Object.keys(properties) } },
        { ...workflow.steps[1]!, operationId: 'decide', parameters: [], requestBody: { payload: Object.fromEntries(Object.keys(properties).map((name) => [name, `$inputs.${name}`])) } },
        { stepId: 'other', operationId: 'openPage' },
      ].map((step) => (step.stepId === 'open' ? { ...step, onSuccess: [{ name: 'done', type: 'end' }] } : step)),
    })
    const begin = async (asking: ReturnType<typeof review>) => {
      const shop = { ...documents.shop, paths: { ...documents.shop.paths, '/decide': { post: { operationId: 'decide' } } } }
      document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { document: { ...arazzo, workflows: [asking] }, documents: { shop }, workflow: asking }))
      await flushPromises()
      document.querySelector<HTMLButtonElement>('.bar-open')!.click()
      await flushPromises()
      const before = document.querySelector('.bar-request')!.textContent
      document.querySelector<HTMLButtonElement>('.bar-run')!.click()
      await vi.waitFor(() => expect(document.querySelector('.bar-question')).not.toBeNull())
      return before
    }
    const buttons = () => [...document.querySelectorAll<HTMLButtonElement>('.bar-choice')]
    const ended = () => vi.waitFor(() => expect(document.querySelector('[data-run-status]')!.getAttribute('data-run-status')).toBe('succeeded'))

    it('with a button per choice, whose call follows', async () => {
      // Act
      const before = await begin(review({ priority: { enum: ['low', 'normal', 'urgent'] }, note: { type: 'string' } }, ['priority']))
      const asked = { text: document.querySelector('.bar-question-message')!.textContent!.trim(), buttons: buttons().map((button) => button.textContent!.trim()), open: document.querySelector('.bar-open')!.textContent!.trim(), summary: document.querySelector('.bar-summary')!.textContent, calls: fetchMock.mock.calls.length }
      buttons()[2]!.click()
      await ended()

      // Assert: neither is asked for before the run, and nothing was sent before the click.
      expect(before).toContain('Asked during the run: priority, note')
      expect(before).not.toContain('Include')
      expect(asked).toEqual({ text: 'What now, demo?', buttons: ['Low', 'Normal', 'Urgent'], open: 'Answer needed', summary: 'Waiting for your answer', calls: 1 })
      expect(JSON.parse(fetchMock.mock.calls[1]![1].body)).toEqual({ priority: 'urgent' })
      expect(document.querySelector('.bar-question')).toBeNull()
      expect(statuses()).toEqual(['signIn succeeded', 'open succeeded', 'other skipped'])
      expect(document.querySelector('[role=progressbar]')!.getAttribute('aria-valuenow')).toBe('100')
    })

    it('with only the answers to a yes or no question that the schema allows, sent as a boolean', async () => {
      // Act
      await begin(review({ approval: { type: 'boolean', enum: [true] } }, ['approval']))
      const offered = buttons().map((button) => button.textContent!.trim())
      buttons()[0]!.click()
      await ended()

      // Assert
      expect(offered).toEqual(['True'])
      expect(JSON.parse(fetchMock.mock.calls[1]![1].body)).toEqual({ approval: true })
    })

    it('with fields, and only goes on once the required ones are filled in', async () => {
      // Act
      await begin(review({ amount: { type: 'integer' }, pin: { type: 'string', format: 'password' } }, ['amount', 'pin']))
      const button = () => document.querySelector<HTMLButtonElement>('.bar-answer')!
      button().click()
      await flushPromises()
      const blocked = [button().getAttribute('aria-disabled'), fetchMock.mock.calls.length]
      await type('amount', '5')
      await type('pin', '4711')
      button().click()
      await ended()
      document.querySelectorAll<HTMLButtonElement>('.bar-step-toggle').forEach((toggle) => toggle.click())
      await flushPromises()

      // Assert
      expect(blocked).toEqual(['true', 1])
      expect(JSON.parse(fetchMock.mock.calls[1]![1].body)).toEqual({ amount: 5, pin: '4711' })
      expect(document.body.textContent).not.toContain('4711')
    })

    it('for the inputs of a workflow that runs first, filled in as far as they are known', async () => {
      // Arrange: its document says what the inputs are somewhere else.
      const first = {
        workflowId: 'first',
        inputs: { $ref: '#/components/inputs/first' },
        steps: [{ stepId: 'login', operationId: 'signIn', requestBody: { payload: { user: '$inputs.user', pin: '$inputs.pin' } } }],
      }
      const inputs = { first: { type: 'object', properties: { user: { type: 'string', default: 'Ada' }, pin: { type: 'string', format: 'password' } }, required: ['user', 'pin'] } }
      const main = { ...workflow, dependsOn: ['first'] }
      document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { document: { ...arazzo, workflows: [main, first], components: { inputs } }, workflow: main }))
      await flushPromises()

      // Act
      document.querySelector<HTMLButtonElement>('.bar-open')!.click()
      await flushPromises()
      document.querySelector<HTMLButtonElement>('.bar-run')!.click()
      await vi.waitFor(() => expect(document.querySelector('.bar-question')).not.toBeNull())
      const asked = { message: document.querySelector('.bar-question-message')!.textContent!.trim(), calls: fetchMock.mock.calls.length }
      await type('pin', '4711')
      document.querySelector<HTMLButtonElement>('.bar-answer')!.click()
      await ended()
      document.querySelectorAll<HTMLButtonElement>('.bar-step-toggle').forEach((toggle) => toggle.click())
      await flushPromises()

      // Assert
      expect(asked).toEqual({ message: 'viewReport depends on first, which runs first with these inputs.', calls: 0 })
      expect(JSON.parse(fetchMock.mock.calls[0]![1].body)).toEqual({ user: 'Ada', pin: '4711' })
      expect(statuses()).toEqual(['←first/login succeeded', 'signIn succeeded', 'open succeeded'])
      expect(document.body.textContent).not.toContain('4711')
    })

    /** Runs a workflow that depends on one with these inputs, which sends them all. */
    const depending = async (properties: Record<string, object>, required: string[]) => {
      const first = {
        workflowId: 'first',
        inputs: { type: 'object', properties, required },
        steps: [{ stepId: 'login', operationId: 'signIn', requestBody: { payload: Object.fromEntries(Object.keys(properties).map((name) => [name, `$inputs.${name}`])) } }],
      }
      const main = { ...workflow, dependsOn: ['first'] }
      const components = { inputs: { name: { type: 'string', example: 'Ada' } } }
      document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { document: { ...arazzo, workflows: [main, first], components }, workflow: main }))
      await flushPromises()
      document.querySelector<HTMLButtonElement>('.bar-open')!.click()
      await flushPromises()
      document.querySelector<HTMLButtonElement>('.bar-run')!.click()
      await flushPromises()
    }
    const sent = () => JSON.parse(fetchMock.mock.calls[0]![1].body)

    it('as JSON for the inputs of a workflow that runs first, when they have no form', async () => {
      // Arrange
      await depending({ who: { type: 'object', properties: { name: { type: 'string' } } }, user: { $ref: '#/components/inputs/name' } }, ['who', 'user'])
      await vi.waitFor(() => expect(document.querySelector('.bar-question')).not.toBeNull())
      const text = () => document.querySelector<HTMLTextAreaElement>('.bar-question textarea')!
      const suggested = JSON.parse(text().value)
      const send = async (value: string) => {
        text().value = value
        text().dispatchEvent(new Event('input', { bubbles: true }))
        await flushPromises()
        document.querySelector<HTMLButtonElement>('.bar-answer')!.click()
        await flushPromises()
        return document.querySelector('.bar-question-error')?.textContent?.trim()
      }

      // Act
      const problems = [await send('{'), await send('[]'), await send('{"user":"Bo"}')]
      const calls = fetchMock.mock.calls.length
      await send('{"user":"Bo","who":{"name":"Cy"}}')
      await ended()

      // Assert
      expect(suggested).toMatchObject({ user: 'Ada' })
      expect(problems).toEqual([expect.stringContaining('The inputs are not valid JSON'), 'The inputs have to be a JSON object', 'Fill in who first'])
      expect(calls).toBe(0)
      expect(sent()).toEqual({ user: 'Bo', who: { name: 'Cy' } })
    })

    it('with a default rather than an example, as when nothing had to be asked', async () => {
      // Act
      await depending({ region: { type: 'string', default: 'eu', example: 'us' }, user: { type: 'string' } }, ['region', 'user'])
      await vi.waitFor(() => expect(document.querySelector('.bar-question')).not.toBeNull())
      await type('user', 'Bo')
      document.querySelector<HTMLButtonElement>('.bar-answer')!.click()
      await ended()

      // Assert
      expect(sent()).toEqual({ region: 'eu', user: 'Bo' })
    })

    it('not at all when every input has a default, and hides a password among them', async () => {
      // Act
      await depending({ pin: { type: 'string', format: 'password', default: 'pin-4711' } }, ['pin'])
      await ended()
      document.querySelectorAll<HTMLButtonElement>('.bar-step-toggle').forEach((toggle) => toggle.click())
      await flushPromises()

      // Assert
      expect(sent()).toEqual({ pin: 'pin-4711' })
      expect(document.body.textContent).toContain('••••••')
      expect(document.body.textContent).not.toContain('pin-4711')
    })

    it('until the run is stopped', async () => {
      // Act
      await begin(review({ priority: { type: 'string', enum: ['low', 'urgent'] } }, ['priority']))
      document.querySelector<HTMLButtonElement>('.bar-stop')!.click()
      await vi.waitFor(() => expect(document.querySelector('.bar-summary')!.textContent).toBe('Stopped'))

      // Assert
      expect(document.querySelector('.bar-question')).toBeNull()
      expect(document.querySelector('.bar-open')!.textContent!.trim()).toBe('Run')
      expect(fetchMock).toHaveBeenCalledOnce()
    })
  })

  it('shows Authentication for a source only when a step needs its credentials', async () => {
    // Arrange
    const shop = {
      ...documents.shop,
      components: { securitySchemes: { key: { type: 'apiKey', in: 'header', name: 'X-Key' } } },
      paths: { '/sign-in': { post: { operationId: 'signIn' } }, '/page': { get: { operationId: 'openPage', security: [{ key: [] }] } } },
    }
    const open = { stepId: 'open', operationId: 'openPage' }
    const nested = { workflowId: 'outer', steps: [{ stepId: 'inner', workflowId: 'needs' }] }
    const needs = { workflowId: 'needs', steps: [open] }
    const shown = async (current: object) => {
      document.body.innerHTML = ''
      document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { workflow: current, documents: { shop }, document: { ...arazzo, workflows: [workflow, needs, nested] } }))
      await flushPromises()
      document.querySelector<HTMLButtonElement>('.bar-open')!.click()
      await flushPromises()
      return [...document.querySelectorAll('.bar-authentication')].map((section) => section.getAttribute('data-source'))
    }

    // Act & Assert
    expect(await shown(needs)).toEqual(['shop'])
    expect(await shown(nested)).toEqual(['shop'])
    // It signs in itself, and passes the token on.
    expect(await shown(workflow)).toEqual([])
  })

  describe('asks to sign in before a run', () => {
    const current = { workflowId: 'needs', steps: [{ stepId: 'open', operationId: 'openPage' }] }
    /** Opens the dialog of a workflow that calls the shop, whose credentials are kept under `name`, and clicks Run. */
    const clickRun = async (name: string, scheme: object, options: object = {}, more: object = {}) => {
      const shop = { ...documents.shop, 'x-scalar-navigation': { name }, security: [{ login: [] }], components: { securitySchemes: { login: scheme } }, ...more }
      document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { workflow: current, documents: { shop }, document: { ...arazzo, workflows: [current] }, options }))
      await flushPromises()
      document.querySelector<HTMLButtonElement>('.bar-open')!.click()
      await flushPromises()
      document.querySelector<HTMLButtonElement>('.bar-run')!.click()
      await flushPromises()
      return shop
    }
    const status = () => document.querySelector('[data-run-status]')?.getAttribute('data-run-status')
    const basic = { type: 'http', scheme: 'basic' }
    const oauth2 = { type: 'oauth2', flows: { authorizationCode: { authorizationUrl: 'https://login.test/authorize', tokenUrl: 'https://login.test/token', scopes: {} } } }
    const client = { authentication: { securitySchemes: { login: { flows: { authorizationCode: { 'x-scalar-client-id': 'scalar' } } } } } }

    it('with the fields of what can be sent, not of a cookie that cannot', async () => {
      // Act
      await clickRun('uncarried', {}, {}, {
        security: [{ session: [] }, { login: [] }],
        components: { securitySchemes: { session: { type: 'apiKey', in: 'cookie', name: 'sid' }, login: basic } },
      })

      // Assert
      const prompt = document.querySelector('.bar-sign-in')!
      expect(prompt.textContent).toContain('Username')
      expect(prompt.textContent).not.toContain('sid')
      expect(fetchMock).not.toHaveBeenCalled()
    })

    it('with a user name and password, and runs once they are entered', async () => {
      // Arrange
      const shop = await clickRun('typed', basic)
      const calls = fetchMock.mock.calls.length
      const shown = document.querySelector('.bar-sign-in')
      const focused = document.activeElement?.closest('.bar-sign-in')
      const behind = ['.bar-run', '.bar-inputs', '.bar-sign-in'].map((selector) => !!document.querySelector(selector)!.closest('[inert]'))
      document.querySelector<HTMLButtonElement>('.bar-sign-in-run')!.click()
      await vi.waitFor(() => expect(document.querySelector('.bar-sign-in-error')?.textContent).toContain('Nothing valid was entered for shop'))
      workflowAuth.eventBusFor(shop).emit('auth:update:security-scheme-secrets', { name: 'login', payload: { type: 'http', 'x-scalar-secret-username': 'demo', 'x-scalar-secret-password': 'demo' } } as any)

      // Act
      document.querySelector<HTMLButtonElement>('.bar-sign-in-run')!.click()

      // Assert
      await vi.waitFor(() => expect(status()).toBe('succeeded'))
      expect(shown).not.toBeNull()
      expect(focused).toBe(shown)
      expect(behind).toEqual([true, true, false])
      expect(document.querySelector('.bar-run')!.closest('[inert]')).toBeNull()
      expect(calls).toBe(0)
      expect(document.querySelector('.bar-sign-in')).toBeNull()
      expect(new Headers(fetchMock.mock.calls[0]![1].headers).get('authorization')).toBe(`Basic ${btoa('demo:demo')}`)
    })

    it('at the provider for single sign-on, and runs right after', async () => {
      // Arrange
      fetchMock.mockImplementation(async (url: string) => json(String(url).endsWith('/token') ? { access_token: 'sso-t0k3n' } : { ok: true }))
      const open = vi.fn((url: URL) => ({ location: { href: `http://page.test/?code=c&state=${new URL(url).searchParams.get('state')}` }, closed: false, close: () => {} }))
      vi.stubGlobal('open', open)

      // Act
      await clickRun('sso', oauth2, client)

      // Assert
      await vi.waitFor(() => expect(status()).toBe('succeeded'))
      expect(open).toHaveBeenCalledTimes(1)
      expect(new Headers(fetchMock.mock.calls.at(-1)![1].headers).get('authorization')).toBe('Bearer sso-t0k3n')
    })

    it('and says why when the window is closed, without calling anything', async () => {
      // Arrange
      vi.stubGlobal('open', () => ({ location: { href: 'about:blank' }, closed: true, close: () => {} }))

      // Act
      await clickRun('closed', oauth2, client)

      // Assert
      await vi.waitFor(() => expect(document.querySelector('.bar-sign-in-error')?.textContent).toContain('Window was closed'))
      expect(status()).toBe('idle')
      expect(fetchMock).not.toHaveBeenCalled()
    })

    it('but does not run when that was cancelled before the provider answered', async () => {
      // Arrange
      const popup = { location: { href: 'about:blank' }, closed: false, close: () => {} }
      let state = ''
      vi.stubGlobal('open', (url: URL) => {
        state = new URL(url).searchParams.get('state')!
        return popup
      })
      fetchMock.mockImplementation(async () => json({ access_token: 'late' }))
      await clickRun('late', oauth2, client)
      await vi.waitFor(() => expect(state).not.toBe(''))

      // Act
      document.querySelector<HTMLButtonElement>('.bar-sign-in-cancel')!.click()
      popup.location.href = `http://page.test/?code=c&state=${state}`

      // Assert
      await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1))
      await flushPromises()
      expect(status()).toBe('idle')
      expect(document.querySelector('.bar-sign-in')).toBeNull()
    })

    it('unless told to run without, and then not again', async () => {
      // Arrange
      await clickRun('anonymous', basic)

      // Act
      document.querySelector<HTMLButtonElement>('.bar-sign-in-skip')!.click()
      await vi.waitFor(() => expect(status()).toBe('succeeded'))
      document.querySelector<HTMLButtonElement>('.bar-run')!.click()

      // Assert
      await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2))
      expect(document.querySelector('.bar-sign-in')).toBeNull()
      expect(new Headers(fetchMock.mock.calls[0]![1]?.headers).get('authorization')).toBeNull()
    })
  })

  it('opens the list of authentication types in the dialog, not behind it', async () => {
    // Arrange
    const shop = {
      ...documents.shop,
      security: [{ key: [] }, { login: [] }],
      components: { securitySchemes: { key: { type: 'apiKey', in: 'header', name: 'X-Key' }, login: { type: 'http', scheme: 'basic' } } },
    }
    const current = { workflowId: 'needs', steps: [{ stepId: 'open', operationId: 'openPage' }] }
    document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { workflow: current, documents: { shop }, document: { ...arazzo, workflows: [current] } }))
    await flushPromises()
    document.querySelector<HTMLButtonElement>('.bar-open')!.click()
    await flushPromises()

    // Act
    ;[...document.querySelectorAll<HTMLButtonElement>('.bar-authentication button')].find((button) => button.textContent?.includes('Auth Type'))!.click()

    // Assert
    await vi.waitFor(() => expect(document.querySelector('.bielu-arazzo-runner-modal #bielu-arazzo-runner-popups')?.textContent).toContain('login'))
  })

  it('calls through the proxy of the Scalar configuration', async () => {
    // Arrange
    fetchMock.mockImplementation(async (url: string) => (String(url).endsWith('sign-in') ? json({ accessToken: 't0k3n' }) : json({ ok: true })))
    document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { options: { proxyUrl: '/proxy' } }))
    await flushPromises()

    // Act
    await run(document.body)

    // Assert
    expect(fetchMock.mock.calls.map(([url]) => url)).toEqual([expect.stringMatching(/^\/proxy\?scalar_url=http.*sign-in$/), expect.stringMatching(/^\/proxy\?scalar_url=http.*page$/)])
  })

  it('hides a cookie wherever it turns up, also in the steps before it was sent', async () => {
    // Arrange
    fetchMock.mockImplementation(async (url: string) => (String(url).endsWith('sign-in') ? json({ accessToken: 's3ss10n-id' }) : json({ echo: 'for s3ss10n-id', pin: 'pin 7q!' })))
    const [signIn, open] = workflow.steps
    const cookies = {
      ...workflow,
      steps: [signIn, { ...open, parameters: [{ name: 'session', in: 'cookie', value: '$steps.signIn.outputs.token' }, { name: 'pin', in: 'cookie', value: '7q' }], outputs: { session: '$request.header.Cookie', pin: '$response.body#/pin' } }],
      outputs: { copied: '$steps.open.outputs.session', pin: '$steps.open.outputs.pin' },
    }
    document.body.append(Object.assign(document.createElement('bielu-arazzo-runner'), context, { workflow: cookies, document: { ...arazzo, workflows: [cookies] }, options: { proxyUrl: '/proxy' } }))
    await flushPromises()

    // Act
    await run(document.body)
    document.querySelectorAll('details').forEach((details) => (details.open = true))
    await flushPromises()

    // Assert
    expect(new Headers(fetchMock.mock.calls[1]![1]!.headers).get('x-scalar-cookie')).toBe('session=s3ss10n-id; pin=7q')
    expect(statuses()).toEqual(['signIn succeeded', 'open succeeded'])
    expect(document.body.textContent).toContain('session=••••••')
    expect(document.body.innerHTML).not.toContain('s3ss10n-id')
    expect(document.body.textContent).toContain('pin ••••••!')
    expect(document.body.textContent).not.toContain('7q')
  })

  it('calls the APIs directly when told to ignore that proxy', async () => {
    // Arrange
    vi.stubGlobal('__BIELU_SCALAR_ARAZZO_RUNNER__', { ignoreProxy: true })
    const view = createArazzoRunnerPlugin(optionsFromPage())().views['arazzo.workflow.actions'][0]!
    fetchMock.mockImplementation(async (url: string) => (String(url).endsWith('sign-in') ? json({ accessToken: 't0k3n' }) : json({ ok: true })))
    render(h(view.component as string, { ...context, options: { proxyUrl: '/proxy' }, ...view.props }), document.body)
    await flushPromises()

    // Act
    await run(document.body)

    // Assert
    expect(fetchMock.mock.calls.map(([url]) => url)).toEqual([expect.stringMatching(/^http.*sign-in$/), expect.stringMatching(/^http.*page$/)])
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
