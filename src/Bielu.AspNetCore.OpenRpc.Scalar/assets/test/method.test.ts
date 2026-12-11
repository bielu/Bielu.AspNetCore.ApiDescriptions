// @vitest-environment happy-dom
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import OpenRpcDocumentView from '../src/components/OpenRpcDocument.vue'
import OpenRpcRef from '../src/components/OpenRpcRef.vue'
import OpenRpcSchema from '../src/components/OpenRpcSchema.vue'
import { traverseOpenRpcDocument } from '../src/helpers/navigation'
import { describeSchema } from '../src/helpers/schema'
import type { OpenRpcDocument } from '../src/types'
import calculatorJson from './fixtures/calculator.openrpc.json'
import refsJson from './fixtures/refs.openrpc.json'

const calculator = calculatorJson as unknown as OpenRpcDocument
const refs = refsJson as unknown as OpenRpcDocument

let wrapper: VueWrapper | undefined
afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
})

/** The sidebar entries the last {@link render} showed, which give each method section its id. */
let navigation: ReturnType<typeof traverseOpenRpcDocument> = []

const render = async (document: OpenRpcDocument) => {
  navigation = traverseOpenRpcDocument({ documentName: 'v1', documentId: 'v1', document: document as unknown as Record<string, unknown> })
  wrapper = mount(OpenRpcDocumentView, {
    attachTo: globalThis.document.body,
    props: { document, documentName: 'v1', navigation },
  })
  await flushPromises()
  return wrapper
}

/**
 * A method's section, found through its sidebar entry: an inline method's id is `v1/method/<name>`, a `$ref` method's
 * also carries its position (`v1/method-ref/<index>/<name>`), so the test does not spell either out.
 */
const section = (view: VueWrapper, name: string) => {
  const entry = navigation.find((candidate) => candidate.title === name)
  if (!entry) {
    throw new Error(`no sidebar entry is titled ${name}`)
  }
  return view.get(`section[id="${entry.id}"]`)
}

/** Text with runs of whitespace collapsed, as a reader sees it. */
const words = (text: string) => text.replace(/\s+/g, ' ').trim()

describe('OpenRpcMethod', () => {
  it('OpenRpcMethod_CalculatorAdd_ShowsParamsResultAndParamStructure', async () => {
    // Act
    const view = await render(calculator)
    const add = section(view, 'add')

    // Assert
    expect(add.get('.bo-method-title code').text()).toBe('add')
    expect(add.get('.bo-method-summary').text()).toBe('Adds two numbers.')
    expect(add.get('.bo-tags').text()).toBe('calculator')
    expect(words(add.get('.bo-param-structure').text())).toContain('Param structure either Params can be sent by name')
    const params = add.findAll('.bo-params > li')
    expect(params.map((param) => words(param.get('.bo-descriptor-heading').text()))).toEqual(['a required', 'b required'])
    expect(params[0]!.get('.bo-schema-type').text()).toBe('number')
    expect(words(add.get('.bo-result .bo-descriptor-heading').text())).toBe('result')
    expect(add.find('.bo-method-servers').exists()).toBe(false)
    expect(add.find('.bo-errors').exists()).toBe(false)
  })

  it('OpenRpcMethod_CalculatorDivideAndSummarize_ShowErrorsAndSchemaLinks', async () => {
    // Act
    const view = await render(calculator)

    // Assert
    expect(words(section(view, 'divide').get('.bo-error-heading').text())).toBe('1 Division by zero.')
    const summarize = section(view, 'summarize')
    expect(summarize.get('.bo-param-structure code').text()).toBe('by-name')
    expect(words(summarize.findAll('.bo-params > li')[1]!.get('.bo-descriptor-heading').text())).toBe('decimals optional')
    expect(summarize.findAll('.bo-params > li')[0]!.get('.bo-schema-type').text()).toBe('number[]')
    const link = summarize.get('.bo-result a.bo-ref-link')
    expect(link.attributes('href')).toBe('#v1/components/schemas/Statistics')
    expect(link.text()).toBe('Statistics')
    expect(summarize.get('.bo-result .bo-schema-type').text()).toBe('object')
    expect(summarize.get('.bo-result details.bo-schema-children summary').text()).toBe('Show Statistics')
    expect(section(view, 'calc.version').text()).toContain('This method takes no params.')
  })

  it('OpenRpcMethod_EverythingThroughRefs_RendersResolvedParts', async () => {
    // Act
    const view = await render(refs)
    const create = section(view, 'createUser')

    // Assert
    expect(create.get('.bo-deprecated').text()).toBe('deprecated')
    expect(create.get('.bo-tags').text()).toBe('users')
    expect(create.get('.bo-description').html()).toContain('<strong>Deprecated:</strong>')
    expect(words(create.get('.bo-method-servers').text())).toContain('write https://write.example.com/rpc The write replica.')
    const params = create.findAll('.bo-params > li')
    expect(words(params[0]!.get('.bo-descriptor-heading').text())).toBe('name required from #/components/contentDescriptors/UserName')
    expect(params[0]!.get('.bo-defined-at a').attributes('href')).toBe('#v1/components/contentDescriptors/UserName')
    expect(params[0]!.get('.bo-schema-detail').text()).toBe('min length 1')
    expect(words(params[1]!.get('.bo-descriptor-heading').text())).toBe('age optional from #/components/contentDescriptors/AliasedAge')
    expect(params[1]!.get('.bo-descriptor-summary').text()).toBe('Age in years.')
    expect(words(create.get('.bo-error-heading').text())).toBe('409 A user with that name exists. from #/components/errors/Conflict')
    expect(words(create.get('.bo-error-data').text())).toContain('"field": "name"')
    expect(words(create.get('.bo-link').text())).toContain('getCreatedUser calls getUser')
    expect(create.get('.bo-link pre').text()).toContain('"id": "$result.id"')
    const extensions = create.findAll('.bo-extensions').at(-1)!
    expect(extensions.get('summary').text()).toBe('Extensions (1)')
    expect(extensions.findAll('dt, dd').map((cell) => cell.text())).toEqual(['x-rate-limit', '10'])
  })

  it('OpenRpcMethod_ExamplePairing_ShowsParamsResultAndTheRequest', async () => {
    // Act
    const view = await render(refs)
    const example = section(view, 'createUser').get('.bo-example')

    // Assert
    expect(words(example.get('.bo-example-heading').text())).toBe('createAda Creates Ada.')
    const [params, result] = example.findAll('.bo-example-side')
    expect(params!.findAll('dt, dd').map((cell) => cell.text())).toEqual(['name', '"Ada"', 'age', '36'])
    expect(words(result!.text())).toContain('"name": "Ada"')
    expect(JSON.parse(example.get('.bo-request pre').text())).toEqual({
      jsonrpc: '2.0',
      method: 'createUser',
      params: { name: 'Ada', age: 36 },
      id: 1,
    })
  })

  it('OpenRpcMethod_MethodRefAndNotification_RenderTheirRequests', async () => {
    // Act
    const view = await render(refs)

    // Assert
    const getUser = section(view, 'getUser')
    expect(getUser.get('.bo-defined-at a').attributes('href')).toBe('#v1/components/methods/getUser')
    expect(JSON.parse(getUser.get('.bo-request pre').text())).toEqual({ jsonrpc: '2.0', method: 'getUser', params: { id: 42 }, id: 1 })
    expect(getUser.get('.bo-params .bo-schema-detail').text()).toBe('int64')
    const notify = section(view, 'notify')
    expect(notify.get('.bo-notification').text()).toContain('notification')
    expect(JSON.parse(notify.get('.bo-request pre').text())).toEqual({ jsonrpc: '2.0', method: 'notify', params: { message: 'Hello' } })
    expect(notify.findAll('.bo-example-side')[1]!.text()).toContain('None')
  })

  it('OpenRpcMethod_UnresolvedRefs_ShowMarkersInPlace', async () => {
    // Act
    const view = await render(refs)
    const list = section(view, 'listUsers')

    // Assert
    const markers = list.findAll('.bo-unresolved')
    expect(markers.map((marker) => [words(marker.text()), marker.attributes('data-reason')])).toEqual([
      ['Unresolved reference #/components/contentDescriptors/Loop', 'cycle'],
      ['Unresolved reference https://example.com/schemas/users.json', 'external'],
      ['Unresolved reference #/components/errors/Missing', 'missing'],
    ])
    expect(markers[0]!.attributes('role')).toBe('note')
    expect(markers[1]!.attributes('title')).toContain('outside this document')
    // The by-position param after the cycle keeps its place.
    expect(list.findAll('.bo-params > li')).toHaveLength(2)
    expect(list.get('.bo-param-structure code').text()).toBe('by-position')
  })

  it('OpenRpcMethod_UnresolvableMethodRef_ShowsTheMarkerUnderItsName', async () => {
    // Act
    const view = await render({ openrpc: '1.4.0', methods: [{ $ref: '#/components/methods/ping' }] })

    // Assert
    const ping = section(view, 'ping')
    expect(ping.get('.bo-method-title').text()).toBe('ping')
    expect(words(ping.get('.bo-unresolved').text())).toBe('Unresolved reference #/components/methods/ping')
    expect(ping.find('.bo-params').exists()).toBe(false)
  })

  it('OpenRpcMethod_UnresolvedTagsExamplesAndLinks_ShowMarkers', async () => {
    // Arrange
    const document = {
      openrpc: '1.4.0',
      methods: [
        {
          name: 'm',
          tags: [{ $ref: '#/components/tags/gone' }],
          params: [{ name: 'p', schema: { type: 'string' } }],
          result: { name: 'r', schema: { type: 'string' } },
          errors: [{ code: -1, message: 'plain' }],
          examples: [
            { $ref: '#/components/examplePairings/gone' },
            {
              name: 'partial',
              params: [{ $ref: '#/components/examples/gone' }, { name: 'p', externalValue: 'https://example.com/p.json' }],
              result: { $ref: 'https://example.com/r.json' },
            },
            { params: [], result: { externalValue: 'https://example.com/r2.json' } },
          ],
          links: [{ $ref: '#/components/links/gone' }, { name: 'l', server: { url: 'ws://other' }, description: 'See *this*.' }],
        },
      ],
    } as unknown as OpenRpcDocument

    // Act
    const view = await render(document)
    const method = section(view, 'm')

    // Assert
    expect(method.get('.bo-tags .bo-unresolved').text()).toContain('#/components/tags/gone')
    expect(method.get('.bo-examples > .bo-unresolved').text()).toContain('#/components/examplePairings/gone')
    const partial = method.findAll('.bo-example')[0]!
    expect(partial.findAll('.bo-unresolved').map((marker) => marker.attributes('data-reason'))).toEqual(['missing', 'external'])
    expect(partial.get('.bo-example-side a').attributes('href')).toBe('https://example.com/p.json')
    expect(words(partial.get('.bo-request-note').text())).toContain('#/components/examples/gone, p')
    expect(JSON.parse(partial.get('.bo-request pre').text())).toEqual({ jsonrpc: '2.0', method: 'm', params: {}, id: 1 })
    const second = method.findAll('.bo-example')[1]!
    expect(second.get('.bo-example-heading').text()).toBe('Example')
    expect(second.findAll('.bo-example-side')[1]!.get('a').attributes('href')).toBe('https://example.com/r2.json')
    expect(method.get('.bo-links .bo-unresolved').text()).toContain('#/components/links/gone')
    expect(words(method.findAll('.bo-link')[1]!.text())).toContain('l at ws://other')
    expect(method.findAll('.bo-link')[1]!.html()).toContain('<em>this</em>')
    expect(words(method.get('.bo-error-heading').text())).toBe('-1 plain')
  })

  it('OpenRpcMethod_PairingWithoutResultAndConflictingParams_ReadAsWritten', async () => {
    // Arrange: a method with a result whose first pairing has none (a notification use, per the spec), and whose
    // second gives `a` twice and an unnamed value for a's position.
    const document = {
      openrpc: '1.4.0',
      methods: [
        {
          name: 'm',
          params: [{ name: 'a', schema: { type: 'number' } }, { name: 'b', schema: { type: 'number' } }],
          result: { name: 'r', schema: { type: 'number' } },
          examples: [
            { name: 'notify', params: [{ name: 'a', value: 1 }] },
            {
              name: 'conflicting',
              params: [{ value: 10 }, { name: 'a', value: 20 }, { name: 'a', value: 30 }],
              result: { value: 1 },
            },
          ],
        },
      ],
    } as unknown as OpenRpcDocument

    // Act
    const view = await render(document)
    const [notify, conflicting] = section(view, 'm').findAll('.bo-example')

    // Assert
    expect(JSON.parse(notify!.get('.bo-request pre').text())).toEqual({ jsonrpc: '2.0', method: 'm', params: { a: 1 } })
    expect(notify!.find('.bo-request-conflicts').exists()).toBe(false)
    expect(JSON.parse(conflicting!.get('.bo-request pre').text())).toEqual({ jsonrpc: '2.0', method: 'm', params: { a: 20 }, id: 1 })
    expect(words(conflicting!.get('.bo-request-conflicts').text())).toContain('same name: a, #1')
  })

  it('OpenRpcMethod_CopyButton_CopiesTheRequest', async () => {
    // Arrange
    vi.useFakeTimers()
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { clipboard: { writeText } })

    try {
      const view = await render(refs)
      const example = section(view, 'getUser').get('.bo-example')

      // Act
      await example.get('.bo-request button').trigger('click')
      await flushPromises()

      // Assert
      expect(JSON.parse(writeText.mock.calls[0]![0] as string)).toMatchObject({ method: 'getUser' })
      expect(example.get('.bo-request-heading [aria-live]').text()).toBe('Copied')
      vi.advanceTimersByTime(2000)
      await flushPromises()
      expect(example.get('.bo-request-heading [aria-live]').text()).toBe('')

      // Act: a page that may not use the clipboard says how to copy instead.
      writeText.mockRejectedValueOnce(new Error('denied'))
      await example.get('.bo-request button').trigger('click')
      await flushPromises()

      // Assert
      expect(example.get('.bo-request-heading [aria-live]').text()).toBe('Select the text to copy it')
    } finally {
      vi.unstubAllGlobals()
      vi.useRealTimers()
    }
  })
})

describe('OpenRpcSchema and OpenRpcRef', () => {
  it('OpenRpcSchema_NestedObject_FoldsPropertiesAndOptions', async () => {
    // Act
    wrapper = mount(OpenRpcSchema, { props: { node: describeSchema(refs, refsJson.components.schemas.User, 'v1') } })

    // Assert
    const properties = wrapper.findAll(':scope > .bo-schema-children > .bo-schema-properties > li')
    expect(properties.map((property) => words(property.get('.bo-schema-heading').text()))).toEqual([
      'id integer required',
      'name string required',
      'role string one of "admin", "member"',
      'address object Address',
      'friends array',
      'contact',
    ])
    expect(properties[3]!.get('summary').text()).toBe('Show Address')
    expect(properties[4]!.get('summary').text()).toBe('Show items')
    expect(words(properties[4]!.get('.bo-schema-items').text())).toContain('Items User')
    expect(properties[5]!.get('summary').text()).toBe('Show options')
    expect(words(properties[5]!.get('.bo-schema-combinator').text())).toContain('One of string email string phone')
  })

  it('OpenRpcSchema_SingleProperty_AndDeprecated_ReadNaturally', async () => {
    // Act
    wrapper = mount(OpenRpcSchema, {
      props: {
        node: describeSchema(undefined, { type: 'object', description: 'An *object*.', properties: { a: { type: 'string', deprecated: true } } }),
        fold: true,
      },
    })

    // Assert
    expect(wrapper.get('summary').text()).toBe('Show 1 property')
    expect(wrapper.get('.bo-schema-description').html()).toContain('<em>object</em>')
    expect(wrapper.get('.bo-schema-properties .bo-badge').text()).toBe('deprecated')
  })

  it('OpenRpcSchema_RefToAnnotatedPrimitive_UnfoldsItsDetails', async () => {
    // Arrange
    const document = {
      components: { schemas: { Limit: { type: 'integer', minimum: 1, maximum: 10, description: 'At most *ten*.' }, Name: { type: 'string' } } },
    }

    // Act
    wrapper = mount(OpenRpcSchema, {
      props: {
        node: describeSchema(document, {
          type: 'object',
          properties: { limit: { $ref: '#/components/schemas/Limit' }, name: { $ref: '#/components/schemas/Name' } },
        }),
      },
    })

    // Assert
    const [limit, name] = wrapper.findAll('.bo-schema-properties > li')
    expect(limit!.get('summary').text()).toBe('Show Limit')
    expect(words(limit!.get('details .bo-schema-heading').text())).toBe('integer ≥ 1 ≤ 10')
    expect(limit!.get('details .bo-schema-description').html()).toContain('<em>ten</em>')
    expect(name!.find('details').exists()).toBe(false)
    expect(words(name!.get('.bo-schema-heading').text())).toContain('name string')
  })

  it('OpenRpcSchema_TruncatedNode_SaysItIsNotDescribedFurther', async () => {
    // Act
    wrapper = mount(OpenRpcSchema, {
      props: { node: { type: 'object', details: [], deprecated: false, properties: [], combinators: [], truncated: true } },
    })

    // Assert
    expect(wrapper.get('.bo-schema-truncated').text()).toContain('too large to show in full')
  })

  it('OpenRpcRef_Link_ScrollsToTheAnchor', async () => {
    // Arrange
    const target = globalThis.document.createElement('div')
    target.id = 'v1/components/schemas/User'
    target.scrollIntoView = vi.fn()
    globalThis.document.body.appendChild(target)

    try {
      wrapper = mount(OpenRpcRef, { props: { reference: '#/components/schemas/User', anchor: target.id, label: 'User' } })

      // Act
      await wrapper.get('a').trigger('click')

      // Assert
      expect(target.scrollIntoView).toHaveBeenCalledWith({ behavior: 'smooth', block: 'start' })
      expect(wrapper.get('a').attributes('title')).toBe('#/components/schemas/User')
    } finally {
      target.remove()
    }
  })

  it('OpenRpcRef_PlainRef_ShowsTheReferenceAsCode', async () => {
    // Act
    wrapper = mount(OpenRpcRef, { props: { reference: '#/x' } })

    // Assert
    expect(wrapper.get('code.bo-ref').text()).toBe('#/x')
  })
})
