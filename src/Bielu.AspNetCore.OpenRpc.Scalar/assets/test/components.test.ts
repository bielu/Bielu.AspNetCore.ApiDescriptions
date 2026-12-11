// @vitest-environment happy-dom
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import OpenRpcDocumentView from '../src/components/OpenRpcDocument.vue'
import { componentCount, componentGroups, groupTitle } from '../src/helpers/components'
import { refAnchor } from '../src/helpers/format'
import { ancestorsOf, traverseOpenRpcDocument } from '../src/helpers/navigation'
import type { OpenRpcDocument, PluginEventBus, PluginNavigationEntry } from '../src/types'
import calculatorJson from './fixtures/calculator.openrpc.json'
import refsJson from './fixtures/refs.openrpc.json'

const calculator = calculatorJson as unknown as OpenRpcDocument
const refs = refsJson as unknown as OpenRpcDocument

let wrapper: VueWrapper | undefined
afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
  vi.unstubAllGlobals()
})

const navigationOf = (document: OpenRpcDocument) =>
  traverseOpenRpcDocument({ documentName: 'v1', documentId: 'v1', document: document as unknown as Record<string, unknown> })

const render = async (document: OpenRpcDocument, eventBus?: PluginEventBus) => {
  wrapper = mount(OpenRpcDocumentView, {
    attachTo: globalThis.document.body,
    props: { document, documentName: 'v1', navigation: navigationOf(document), eventBus },
  })
  await flushPromises()
  return wrapper
}

/** Every id in a sidebar tree, children included. */
const allIds = (entries: PluginNavigationEntry[]): string[] => entries.flatMap((entry) => [entry.id, ...allIds(entry.children ?? [])])

/** The element with an id; ids hold `/`, so not through a `#id` selector. */
const byId = (id: string) => globalThis.document.getElementById(id)

/** Text with runs of whitespace collapsed, as a reader sees it. */
const words = (text: string) => text.replace(/\s+/g, ' ').trim()

const component = (view: VueWrapper, anchor: string) => view.get(`li[id="${anchor}"]`)

describe('componentGroups', () => {
  it('componentGroups_RefsFixture_ListsGroupsInTheSpecificationOrder', () => {
    // Act
    const groups = componentGroups(refs, 'v1')

    // Assert
    expect(groups.map((group) => group.group)).toEqual([
      'methods',
      'contentDescriptors',
      'schemas',
      'errors',
      'examples',
      'examplePairings',
      'links',
      'tags',
    ])
    expect(groups[1]!.title).toBe('Content descriptors')
    expect(groups[1]!.anchor).toBe('v1/components/contentDescriptors')
    expect(groups[1]!.items.map((item) => item.anchor)).toContain('v1/components/contentDescriptors/AliasedAge')
    expect(componentCount(groups)).toBe(16)
  })

  it('componentGroups_UnknownEmptyAndExtensionGroups_KeepsUnknownDropsTheRest', () => {
    // Arrange
    const document = {
      components: {
        'x-owner': { team: 'rpc' },
        custom: { Thing: { a: 1 } },
        errors: {},
        schemas: { A: { type: 'string' } },
        broken: 'not a map',
      },
    }

    // Act
    const groups = componentGroups(document, 'd')

    // Assert
    expect(groups.map((group) => [group.group, group.title])).toEqual([
      ['schemas', 'Schemas'],
      ['custom', 'custom'],
    ])
    expect(componentGroups({}, 'd')).toEqual([])
    expect(componentGroups(undefined, 'd')).toEqual([])
  })

  it('groupTitle_BothPairingSpellings_ReadTheSame', () => {
    // Act / Assert
    expect(groupTitle('examplePairings')).toBe('Example pairings')
    expect(groupTitle('examplePairingObjects')).toBe('Example pairings')
    expect(groupTitle('other')).toBe('other')
  })

  it('groupTitle_GroupNamedLikeAnObjectMember_IsTitledByItsKey', () => {
    // Arrange
    const document = { components: { constructor: { Thing: { a: 1 } }, toString: { Other: { b: 2 } } } }

    // Act
    const groups = componentGroups(document, 'd')

    // Assert
    expect(groups.map((group) => group.title)).toEqual(['constructor', 'toString'])
    expect(groupTitle('hasOwnProperty')).toBe('hasOwnProperty')
  })

  it('refAnchor_ComponentRefWithDocumentId_ReturnsTheAnchor', () => {
    // Act / Assert
    expect(refAnchor('#/components/schemas/User', 'v1')).toBe('v1/components/schemas/User')
    expect(refAnchor('#/components/schemas/User', undefined)).toBeUndefined()
    expect(refAnchor('#/info', 'v1')).toBeUndefined()
    expect(refAnchor(undefined, 'v1')).toBeUndefined()
  })
})

describe('ancestorsOf', () => {
  it('ancestorsOf_ComponentEntries_ListsTheirGroupAndTheComponentsEntry', () => {
    // Act
    const ancestors = ancestorsOf(navigationOf(refs))

    // Assert
    expect(ancestors.get('v1/components/schemas/User')).toEqual(['v1/components', 'v1/components/schemas'])
    expect(ancestors.get('v1/components/schemas')).toEqual(['v1/components'])
    expect(ancestors.has('v1/components')).toBe(false)
    expect(ancestors.has('v1/method/createUser')).toBe(false)
  })
})

describe('OpenRpcComponents', () => {
  it('OpenRpcComponents_Calculator_ShowsTheStatisticsSchema', async () => {
    // Act
    const view = await render(calculator)

    // Assert
    const page = view.get('section.bo-components')
    expect(words(page.get('.bo-section-title').text())).toBe('Components 1')
    expect(words(page.get('.bo-component-group h3').text())).toBe('Schemas 1')
    const statistics = component(view, 'v1/components/schemas/Statistics')
    expect(statistics.get('.bo-component-title').text()).toBe('Statistics')
    expect(statistics.findAll('.bo-schema-properties > li .bo-schema-name').map((name) => name.text())).toEqual([
      'count',
      'min',
      'max',
      'mean',
    ])
  })

  it('OpenRpcComponents_RefsFixture_DrawsEachGroupItsOwnWay', async () => {
    // Act
    const view = await render(refs)

    // Assert
    expect(view.findAll('.bo-component-group h3').map((heading) => words(heading.text()))).toEqual([
      'Methods 1',
      'Content descriptors 6',
      'Schemas 2',
      'Errors 1',
      'Examples 3',
      'Example pairings 1',
      'Links 1',
      'Tags 1',
    ])
    const getUser = component(view, 'v1/components/methods/getUser')
    expect(words(getUser.text())).toContain('getUser listed as getUser')
    expect(getUser.get('a.bo-ref-link').attributes('href')).toBe('#v1/method-ref/0/getUser')
    expect(getUser.text()).toContain('Gets a user by id.')

    const userName = component(view, 'v1/components/contentDescriptors/UserName')
    expect(words(userName.get('.bo-descriptor-heading').text())).toBe('name required')
    expect(userName.get('.bo-schema-type').text()).toBe('string')

    const aliased = component(view, 'v1/components/contentDescriptors/AliasedAge')
    expect(aliased.get('.bo-defined-at a').attributes('href')).toBe('#v1/components/contentDescriptors/Age')

    const user = component(view, 'v1/components/schemas/User')
    expect(user.findAll(':scope > div > .bo-schema > .bo-schema-children > .bo-schema-properties > li').length).toBe(6)

    const conflict = component(view, 'v1/components/errors/Conflict')
    expect(words(conflict.get('.bo-error-heading').text())).toBe('409 A user with that name exists.')
    expect(words(conflict.get('.bo-error-data').text())).toContain('"field": "name"')

    const adaAge = component(view, 'v1/components/examples/AdaAge')
    expect(adaAge.get('.bo-example-name').text()).toBe('age')
    expect(adaAge.get('pre').text()).toBe('36')

    const pairing = component(view, 'v1/components/examplePairings/CreateAda')
    expect(pairing.text()).toContain('Creates Ada.')
    expect(pairing.findAll('.bo-component-examples a').map((link) => link.attributes('href'))).toEqual([
      '#v1/components/examples/AdaName',
      '#v1/components/examples/AdaAge',
    ])
    expect(pairing.text()).toContain('"Ada"')

    const link = component(view, 'v1/components/links/GetCreatedUser')
    expect(words(link.get('.bo-link-heading').text())).toBe('getCreatedUser calls getUser')
    expect(link.text()).toContain('$result.id')

    expect(words(component(view, 'v1/components/tags/users').text())).toContain('users User management.')
  })

  it('OpenRpcComponents_RefCycle_ShowsTheUnresolvedMarkerInPlace', async () => {
    // Act
    const view = await render(refs)

    // Assert
    for (const name of ['Loop', 'LoopBack']) {
      const marker = component(view, `v1/components/contentDescriptors/${name}`).get('.bo-unresolved')
      expect(marker.attributes('data-reason')).toBe('cycle')
    }
  })

  it('OpenRpcComponents_RefsAndUnknownGroups_ShowWhatTheyReferToOrJson', async () => {
    // Arrange
    const document = {
      openrpc: '1.4.0',
      methods: [{ name: 'ping' }],
      components: {
        errors: {
          Alias: { $ref: '#/components/errors/Base' },
          Base: { code: 1, message: 'Base error.' },
          Gone: { $ref: '#/components/errors/Nowhere' },
        },
        examples: {
          Remote: { name: 'remote', externalValue: 'https://example.com/value.json' },
        },
        examplePairingObjects: {
          Empty: { name: 'empty', params: [{ $ref: 'https://example.com/x' }] },
        },
        links: { Elsewhere: { name: 'elsewhere', server: { url: 'https://other.example.com' } } },
        custom: { Thing: { a: 1, 'x-note': 'kept' } },
        'x-owner': 'rpc team',
      },
    } as unknown as OpenRpcDocument

    // Act
    const view = await render(document)

    // Assert
    const alias = component(view, 'v1/components/errors/Alias')
    expect(words(alias.get('.bo-defined-at').text())).toBe('Same as #/components/errors/Base')
    expect(alias.get('.bo-defined-at a').attributes('href')).toBe('#v1/components/errors/Base')
    expect(words(alias.get('.bo-error-heading').text())).toBe('1 Base error.')
    expect(component(view, 'v1/components/errors/Gone').get('.bo-unresolved').attributes('data-reason')).toBe('missing')
    expect(component(view, 'v1/components/examples/Remote').get('a').attributes('href')).toBe('https://example.com/value.json')
    const empty = component(view, 'v1/components/examplePairingObjects/Empty')
    expect(empty.get('.bo-unresolved').attributes('data-reason')).toBe('external')
    expect(words(empty.findAll('.bo-example-side')[1]!.text())).toBe('Result None')
    expect(component(view, 'v1/components/links/Elsewhere').text()).toContain('https://other.example.com')
    const thing = component(view, 'v1/components/custom/Thing')
    expect(thing.get('pre').text()).toContain('"a": 1')
    expect(thing.get('.bo-extensions').text()).toContain('x-note')
    expect(view.get('.bo-components > .bo-extensions').text()).toContain('x-owner')
  })

  it('OpenRpcComponents_PairingWithExternalValues_LinksToThem', async () => {
    // Arrange
    const document = {
      openrpc: '1.4.0',
      methods: [{ name: 'ping' }],
      components: {
        examplePairings: {
          Remote: {
            name: 'remote',
            params: [
              { name: 'input', externalValue: 'https://example.com/input.json' },
              { name: 'inline', value: 2 },
            ],
            result: { name: 'output', externalValue: 'https://example.com/output.json' },
          },
        },
      },
    } as unknown as OpenRpcDocument

    // Act
    const view = await render(document)

    // Assert
    const [params, result] = component(view, 'v1/components/examplePairings/Remote').findAll('.bo-example-side')
    expect(params!.findAll('a').map((link) => link.attributes('href'))).toEqual(['https://example.com/input.json'])
    expect(params!.findAll('pre').map((pre) => pre.text())).toEqual(['2'])
    expect(result!.get('a').attributes('href')).toBe('https://example.com/output.json')
    expect(result!.find('pre').exists()).toBe(false)
  })

  it('OpenRpcComponents_EveryLink_LeadsToAnAnchorOnThePage', async () => {
    for (const document of [calculator, refs]) {
      // Act
      const view = await render(document)
      const targets = view.findAll('a.bo-ref-link').map((link) => link.attributes('href')!.slice(1))

      // Assert
      expect(targets.length).toBeGreaterThan(0)
      for (const target of targets) {
        expect(byId(target), target).not.toBeNull()
      }
      wrapper!.unmount()
      wrapper = undefined
    }
    const view = await render(refs)
    const targets = view.findAll('a.bo-ref-link').map((link) => link.attributes('href'))
    expect(targets).toContain('#v1/components/methods/getUser')
    expect(targets).toContain('#v1/components/schemas/User')
    expect(targets).toContain('#v1/components/contentDescriptors/UserResult')
  })

  it('OpenRpcDocument_EverySidebarEntry_HasItsSectionForDeepLinks', async () => {
    for (const document of [calculator, refs]) {
      // Arrange
      const ids = allIds(navigationOf(document))

      // Act
      await render(document)

      // Assert
      expect(ids.length).toBeGreaterThan(0)
      for (const id of ids) {
        expect(byId(id), id).not.toBeNull()
      }
      wrapper!.unmount()
      wrapper = undefined
    }
  })
})

describe('OpenRpcDocument navigation', () => {
  it('OpenRpcDocument_ComponentLink_NavigatesThroughScalar', async () => {
    // Arrange
    const eventBus = { emit: vi.fn() }
    const view = await render(refs, eventBus)

    // Act
    await view.get('[id="v1/method/createUser"] .bo-result .bo-defined-at a').trigger('click')
    await flushPromises()

    // Assert
    expect(eventBus.emit).toHaveBeenCalledWith('scroll-to:nav-item', { id: 'v1/components/contentDescriptors/UserResult' })
  })

  it('OpenRpcDocument_LinkToAFilteredOutComponent_ClearsTheFilterFirst', async () => {
    // Arrange
    const eventBus = { emit: vi.fn() }
    const view = await render(refs, eventBus)
    await view.get('.bo-filter-input').setValue('createUser')
    expect(byId('v1/components/contentDescriptors/UserResult')!.style.display).toBe('none')

    // Act
    await view.get('[id="v1/method/createUser"] .bo-result .bo-defined-at a').trigger('click')
    await flushPromises()

    // Assert
    expect((view.get('.bo-filter-input').element as HTMLInputElement).value).toBe('')
    expect(byId('v1/components/contentDescriptors/UserResult')!.style.display).toBe('')
    expect(eventBus.emit).toHaveBeenCalledWith('scroll-to:nav-item', { id: 'v1/components/contentDescriptors/UserResult' })
  })

  it('OpenRpcDocument_ComponentLinkWithoutScalar_ScrollsToTheAnchor', async () => {
    // Arrange
    const view = await render(refs)
    const target = byId('v1/components/schemas/User')!
    target.scrollIntoView = vi.fn()

    // Act
    await view.get('[id="v1/components/contentDescriptors/UserResult"] .bo-schema-heading a').trigger('click')
    await flushPromises()

    // Assert
    expect(target.scrollIntoView).toHaveBeenCalledWith({ behavior: 'smooth', block: 'start' })
  })

  it('OpenRpcDocument_ComponentInView_OpensItsGroupsAndSelectsIt', async () => {
    // Arrange
    let report: ((records: { target: Element; isIntersecting: boolean }[]) => void) | undefined
    vi.stubGlobal(
      'IntersectionObserver',
      class {
        constructor(callback: typeof report) {
          report = callback
        }
        observe() {}
        disconnect() {}
      },
    )
    const eventBus = { emit: vi.fn() }
    await render(refs, eventBus)

    // Act
    const entry = (id: string) => ({ target: byId(id)!, isIntersecting: true })
    report!([entry('v1/components'), entry('v1/components/schemas'), entry('v1/components/schemas/User')])
    report!([entry('v1/components/schemas/User')])
    report!([entry('v1/method/notify'), { target: byId('v1/components')!, isIntersecting: false }])

    // Assert
    expect(eventBus.emit.mock.calls).toEqual([
      ['toggle:nav-item', { id: 'v1/components', open: true }],
      ['toggle:nav-item', { id: 'v1/components/schemas', open: true }],
      ['intersecting:nav-item', { id: 'v1/components/schemas/User' }],
      ['intersecting:nav-item', { id: 'v1/components/schemas/User' }],
      ['intersecting:nav-item', { id: 'v1/components/schemas/User' }],
    ])
  })

  it('OpenRpcDocument_AtThePageEnd_SelectsTheLastSectionOnScreen', async () => {
    // Arrange
    let report: ((records: { target: Element; isIntersecting: boolean }[]) => void) | undefined
    vi.stubGlobal(
      'IntersectionObserver',
      class {
        constructor(callback: typeof report) {
          report = callback
        }
        observe() {}
        disconnect() {}
      },
    )
    const eventBus = { emit: vi.fn() }
    await render(calculator, eventBus)
    // The page is scrolled to its end: calc.version is still in the top band, Statistics below it on screen.
    vi.stubGlobal('scrollY', 1000)
    vi.stubGlobal('innerHeight', 800)
    Object.defineProperty(globalThis.document.documentElement, 'scrollHeight', { value: 1800, configurable: true })
    const place = (id: string, top: number, height: number) =>
      (byId(id)!.getBoundingClientRect = () => ({ top, bottom: top + height, height }) as DOMRect)
    place('v1/method/calc.version', 100, 300)
    place('v1/components', 450, 300)
    place('v1/components/schemas', 500, 250)
    place('v1/components/schemas/Statistics', 540, 200)

    try {
      // Act
      report!([{ target: byId('v1/method/calc.version')!, isIntersecting: true }])

      // Assert
      expect(eventBus.emit).toHaveBeenLastCalledWith('intersecting:nav-item', { id: 'v1/components/schemas/Statistics' })
    } finally {
      delete (globalThis.document.documentElement as unknown as Record<string, unknown>).scrollHeight
    }
  })

  it('OpenRpcDocument_ScrollToThePageEndWithoutAnObserverReport_SelectsTheLastSectionOnScreen', async () => {
    // Arrange: the observer never reports, as when no section crosses the band's edge on the way down.
    vi.stubGlobal(
      'IntersectionObserver',
      class {
        observe() {}
        disconnect() {}
      },
    )
    const eventBus = { emit: vi.fn() }
    await render(calculator, eventBus)
    vi.stubGlobal('scrollY', 1000)
    vi.stubGlobal('innerHeight', 800)
    Object.defineProperty(globalThis.document.documentElement, 'scrollHeight', { value: 1800, configurable: true })
    const place = (id: string, top: number, height: number) =>
      (byId(id)!.getBoundingClientRect = () => ({ top, bottom: top + height, height }) as DOMRect)
    place('v1/method/calc.version', 100, 300)
    place('v1/components/schemas/Statistics', 540, 200)

    try {
      // Act
      window.dispatchEvent(new Event('scroll'))

      // Assert
      await vi.waitFor(() =>
        expect(eventBus.emit).toHaveBeenLastCalledWith('intersecting:nav-item', { id: 'v1/components/schemas/Statistics' }),
      )
    } finally {
      delete (globalThis.document.documentElement as unknown as Record<string, unknown>).scrollHeight
    }
  })

  it('OpenRpcDocument_ScrollAwayFromThePageEnd_LeavesSelectionToTheObserver', async () => {
    // Arrange
    vi.stubGlobal(
      'IntersectionObserver',
      class {
        observe() {}
        disconnect() {}
      },
    )
    const eventBus = { emit: vi.fn() }
    await render(calculator, eventBus)

    // Act
    window.dispatchEvent(new Event('scroll'))
    await new Promise((resolve) => requestAnimationFrame(resolve))

    // Assert
    expect(eventBus.emit).not.toHaveBeenCalled()
  })
})
