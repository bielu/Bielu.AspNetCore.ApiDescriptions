// @vitest-environment happy-dom
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import OpenRpcDocumentView from '../src/components/OpenRpcDocument.vue'
import { componentGroups } from '../src/helpers/components'
import { toMethodSections, traverseOpenRpcDocument } from '../src/helpers/navigation'
import { methodEntries } from '../src/helpers/resolve'
import { filterEntries, filterSummary, searchEntries, searchTerms } from '../src/helpers/search'
import type { OpenRpcDocument } from '../src/types'
import calculatorJson from './fixtures/calculator.openrpc.json'
import refsJson from './fixtures/refs.openrpc.json'

const calculator = calculatorJson as unknown as OpenRpcDocument
const refs = refsJson as unknown as OpenRpcDocument

const navigationOf = (document: OpenRpcDocument) =>
  traverseOpenRpcDocument({ documentName: 'v1', documentId: 'v1', document: document as unknown as Record<string, unknown> })

const entriesOf = (document: OpenRpcDocument) =>
  searchEntries(
    document,
    toMethodSections(document, navigationOf(document)),
    methodEntries(document),
    componentGroups(document, 'v1'),
  )

let wrapper: VueWrapper | undefined
afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
})

describe('search', () => {
  it('searchEntries_Calculator_ListsMethodsThenComponents', () => {
    // Act
    const entries = entriesOf(calculator)

    // Assert
    expect(entries.map((entry) => [entry.kind, entry.id])).toEqual([
      ['method', 'v1/method/add'],
      ['method', 'v1/method/subtract'],
      ['method', 'v1/method/divide'],
      ['method', 'v1/method/summarize'],
      ['method', 'v1/method/calc.version'],
      ['component', 'v1/components/schemas/Statistics'],
    ])
    expect(entries[0]!.text).toBe('add\nadds two numbers.\ncalculator')
    expect(entries[5]).toMatchObject({ name: 'Statistics', group: 'schemas', text: 'schemas\nschemas\nstatistics' })
  })

  it('searchEntries_MethodRefAndTagRef_SearchWhatTheyResolveTo', () => {
    // Act
    const entries = entriesOf(refs)

    // Assert
    expect(entries.find((entry) => entry.id === 'v1/method-ref/0/getUser')!.text).toBe('getuser\ngets a user by id.')
    expect(entries.find((entry) => entry.id === 'v1/method/createUser')!.text).toBe('createuser\ncreates a user.\nusers')
  })

  it('searchEntries_MethodRefToAMethodNamedOtherwise_IsFoundByBothNames', () => {
    // Arrange
    const document = {
      openrpc: '1.4.0',
      methods: [{ $ref: '#/components/methods/Alias' }],
      components: { methods: { Alias: { name: 'realMethod', params: [] } } },
    } as unknown as OpenRpcDocument

    // Act
    const entries = entriesOf(document)

    // Assert
    expect(entries[0]!.text).toBe('alias\nrealmethod')
    expect([...filterEntries(entries, 'realmethod')!.ids]).toEqual(['v1/method-ref/0/Alias'])
    expect([...filterEntries(entries, 'alias')!.ids]).toEqual(['v1/method-ref/0/Alias', 'v1/components/methods/Alias'])
  })

  it('filterEntries_EmptyQuery_IsUndefined', () => {
    // Act / Assert
    expect(filterEntries(entriesOf(refs), '')).toBeUndefined()
    expect(filterEntries(entriesOf(refs), '   ')).toBeUndefined()
    expect(searchTerms('  Schemas   USER ')).toEqual(['schemas', 'user'])
  })

  it('filterEntries_TagName_FindsTheMethodsTaggedWithIt', () => {
    // Act
    const filter = filterEntries(entriesOf(calculator), 'calculator div')!

    // Assert
    expect([...filter.ids]).toEqual(['v1/method/divide'])
    expect(filter).toMatchObject({ matchingMethods: 1, totalMethods: 5, matchingComponents: 0, totalComponents: 1 })
    expect(filterSummary(filter)).toBe('1 of 5 methods, 0 of 1 component')
  })

  it('filterEntries_GroupAndName_FindTheComponent', () => {
    // Act
    const filter = filterEntries(entriesOf(refs), 'schemas user')!

    // Assert
    expect([...filter.ids]).toEqual(['v1/components/schemas/User'])
    expect(filterSummary(filter)).toBe('0 of 4 methods, 1 of 16 components')
  })

  it('filterEntries_GroupHeading_FindsTheWholeGroup', () => {
    // Act
    const filter = filterEntries(entriesOf(refs), 'content descriptors')!

    // Assert
    expect(filter.matchingComponents).toBe(6)
    expect(filter.matchingMethods).toBe(0)
  })

  it('filterSummary_OneMethodNoComponents_ReadsInTheSingular', () => {
    // Act / Assert
    expect(
      filterSummary({ ids: new Set(), matchingMethods: 1, totalMethods: 1, matchingComponents: 0, totalComponents: 0 }),
    ).toBe('1 of 1 method')
  })

  it('OpenRpcDocument_Filter_HidesWhatDoesNotMatch', async () => {
    // Arrange
    wrapper = mount(OpenRpcDocumentView, {
      attachTo: globalThis.document.body,
      props: { document: refs, documentName: 'v1', navigation: navigationOf(refs) },
    })
    await flushPromises()
    const shown = (id: string) => globalThis.document.getElementById(id)!.style.display !== 'none'

    // Act
    await wrapper.get('.bo-filter-input').setValue('user')

    // Assert
    expect(shown('v1/method-ref/0/getUser')).toBe(true)
    expect(shown('v1/method/listUsers')).toBe(true)
    expect(shown('v1/method/notify')).toBe(false)
    expect(shown('v1/components/schemas/User')).toBe(true)
    expect(shown('v1/components/schemas/Address')).toBe(false)
    expect(shown('v1/components/errors')).toBe(false)
    expect(wrapper.get('.bo-filter [aria-live]').text()).toMatch(/^3 of 4 methods, \d+ of 16 components$/)

    // Act
    await wrapper.get('.bo-filter-input').setValue('notify')

    // Assert
    expect(shown('v1/components')).toBe(false)
    expect(shown('v1/method/notify')).toBe(true)

    // Act
    await wrapper.get('.bo-filter-input').setValue('nothing-matches-this')

    // Assert
    expect(wrapper.get('.bo-filter-empty').text()).toBe('No method or component matches “nothing-matches-this”.')
  })
})
