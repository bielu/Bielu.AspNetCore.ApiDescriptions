import { describe, expect, it } from 'vitest'
import {
  componentsSectionId,
  hasComponents,
  isOpenRpcDocument,
  methodsOf,
  refName,
  toMethodSections,
  traverseOpenRpcDocument,
} from '../src/helpers/navigation'
import calculatorJson from './fixtures/calculator.openrpc.json'

const calculator = calculatorJson as unknown as Record<string, unknown>

describe('isOpenRpcDocument', () => {
  it('claims the calculator document', () => {
    // Act / Assert
    expect(isOpenRpcDocument(calculator)).toBe(true)
  })

  it('claims a document with an empty method list', () => {
    // Act / Assert
    expect(isOpenRpcDocument({ openrpc: '1.3.2', methods: [] })).toBe(true)
  })

  it.each([
    ['an OpenAPI document', { openapi: '3.1.0', paths: {} }],
    ['an AsyncAPI document', { asyncapi: '3.0.0', channels: {} }],
    ['a numeric version', { openrpc: 1.4, methods: [] }],
    ['methods that are not an array', { openrpc: '1.4.0', methods: {} }],
    ['no methods', { openrpc: '1.4.0' }],
  ])('rejects %s', (_, document) => {
    // Act / Assert
    expect(isOpenRpcDocument(document as Record<string, unknown>)).toBe(false)
  })
})

describe('traverseOpenRpcDocument', () => {
  it('lists every method in document order, then the components', () => {
    // Act
    const entries = traverseOpenRpcDocument({ documentName: 'v1', documentId: 'v1', document: calculator })

    // Assert
    expect(entries).toEqual([
      { id: 'v1/method/add', title: 'add', kind: 'method' },
      { id: 'v1/method/subtract', title: 'subtract', kind: 'method' },
      { id: 'v1/method/divide', title: 'divide', kind: 'method' },
      { id: 'v1/method/summarize', title: 'summarize', kind: 'method' },
      { id: 'v1/method/calc.version', title: 'calc.version', kind: 'method' },
      {
        id: 'v1/components',
        title: 'Components',
        kind: 'components',
        children: [
          {
            id: 'v1/components/schemas',
            title: 'Schemas',
            kind: 'component-group',
            children: [{ id: 'v1/components/schemas/Statistics', title: 'Statistics', kind: 'component' }],
          },
        ],
      },
    ])
  })

  it('leaves out the components entry when every component map is empty', () => {
    // Arrange
    const document = { openrpc: '1.4.0', methods: [{ name: 'ping' }], components: { schemas: {}, errors: {} } }

    // Act
    const entries = traverseOpenRpcDocument({ documentName: 'v1', documentId: 'doc', document })

    // Assert
    expect(entries).toEqual([{ id: 'doc/method/ping', title: 'ping', kind: 'method' }])
  })

  it('titles a $ref method by the last segment of its reference rather than dropping it', () => {
    // Arrange
    const document = {
      openrpc: '1.4.0',
      methods: [{ name: 'first' }, { $ref: '#/components/methods/shared~1op' }, { name: 'last' }],
    }

    // Act
    const entries = traverseOpenRpcDocument({ documentName: 'v1', documentId: 'doc', document })

    // Assert
    expect(entries.map((entry) => entry.id)).toEqual(['doc/method/first', 'doc/method-ref/1/shared/op', 'doc/method/last'])
    expect(entries[1]!.title).toBe('shared/op')
  })

  it('gives a $ref method an id of its own when its title matches another method', () => {
    // Arrange
    const document = {
      openrpc: '1.4.0',
      methods: [{ name: 'common' }, { $ref: '#/x-methods/common' }, { $ref: '#/components/methods/common' }],
    }

    // Act
    const entries = traverseOpenRpcDocument({ documentName: 'v1', documentId: 'doc', document })

    // Assert
    expect(entries.map((entry) => entry.title)).toEqual(['common', 'common', 'common'])
    expect(new Set(entries.map((entry) => entry.id)).size).toBe(3)
  })

  it('skips entries that are neither a method nor a reference', () => {
    // Arrange
    const document = { openrpc: '1.4.0', methods: [null, 'add', { summary: 'no name' }, { name: '' }, { name: 'ok' }] }

    // Act
    const entries = traverseOpenRpcDocument({ documentName: 'v1', documentId: 'doc', document })

    // Assert
    expect(entries.map((entry) => entry.title)).toEqual(['ok'])
  })
})

describe('helpers', () => {
  it('refName falls back to the whole reference when it ends in a slash', () => {
    // Act / Assert
    expect(refName('#/components/methods/')).toBe('#/components/methods/')
    expect(refName('#/components/methods/a~0b')).toBe('a~b')
  })

  it('methodsOf keeps each method summary and tolerates a missing document', () => {
    // Act / Assert
    expect(methodsOf(calculator)[0]).toEqual({ name: 'add', summary: 'Adds two numbers.' })
    expect(methodsOf(undefined)).toEqual([])
  })

  it('hasComponents is false without a components object', () => {
    // Act / Assert
    expect(hasComponents({ openrpc: '1.4.0', methods: [] })).toBe(false)
    expect(hasComponents(calculator)).toBe(true)
  })

  it('toMethodSections pairs methods with the entries Scalar hands back, by position', () => {
    // Arrange
    const navigation = traverseOpenRpcDocument({ documentName: 'v1', documentId: 'x', document: calculator })

    // Act
    const sections = toMethodSections(calculator as never, navigation)

    // Assert
    expect(sections.map((section) => section.id)).toEqual(navigation.slice(0, 5).map((entry) => entry.id))
    expect(componentsSectionId(navigation)).toBe('x/components')
    expect(toMethodSections(calculator as never, [])).toEqual([])
  })
})
