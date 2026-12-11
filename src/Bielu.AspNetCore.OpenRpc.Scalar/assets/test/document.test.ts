// @vitest-environment happy-dom
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import OpenRpcDocumentView from '../src/components/OpenRpcDocument.vue'
import { traverseOpenRpcDocument } from '../src/helpers/navigation'
import type { OpenRpcDocument } from '../src/types'
import calculatorJson from './fixtures/calculator.openrpc.json'

const calculator = calculatorJson as unknown as OpenRpcDocument

let wrapper: VueWrapper | undefined
afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
})

const render = async (document: OpenRpcDocument, extra: Record<string, unknown> = {}) => {
  wrapper = mount(OpenRpcDocumentView, {
    attachTo: globalThis.document.body,
    props: {
      document,
      documentName: 'v1',
      navigation: traverseOpenRpcDocument({ documentName: 'v1', documentId: 'v1', document: document as unknown as Record<string, unknown> }),
      ...extra,
    },
  })
  await flushPromises()
  return wrapper
}

describe('OpenRpcDocument', () => {
  it('shows the info header and the servers', async () => {
    // Act
    const view = await render(calculator)

    // Assert
    expect(view.find('.bo-title').text()).toContain('Calculator')
    expect(view.find('.bo-version').text()).toBe('1.0.0')
    expect(view.find('.bo-description').html()).toContain('A calculator served over JSON-RPC on a WebSocket.')
    expect(view.find('.bo-kicker').text()).toContain('OpenRPC 1.4.0 · 5 methods')
    expect(view.find('.bo-servers').text()).toContain('local')
    expect(view.find('.bo-servers code').text()).toBe('ws://localhost:5280/rpc')
  })

  it('skips a description that is not a string instead of failing the render', async () => {
    // Arrange
    const document = { openrpc: '1.4.0', methods: [], info: { title: 'Odd', version: '1', description: 123 } }

    // Act
    const view = await render(document as unknown as OpenRpcDocument)

    // Assert
    expect(view.find('.bo-title').text()).toContain('Odd')
    expect(view.find('.bo-description').exists()).toBe(false)
  })

  it('draws a section per method, anchored by its sidebar entry id, with its summary', async () => {
    // Act
    const view = await render(calculator)

    // Assert
    const sections = view.findAll('section.bo-method')
    expect(sections.map((section) => section.attributes('id'))).toEqual([
      'v1/method/add',
      'v1/method/subtract',
      'v1/method/divide',
      'v1/method/summarize',
      'v1/method/calc.version',
    ])
    expect(sections[0]!.find('code').text()).toBe('add')
    expect(sections[0]!.text()).toContain('Adds two numbers.')
    expect(view.find('section.bo-components').attributes('id')).toBe('v1/components')
    expect(view.find('section.bo-components .bo-component-group').attributes('id')).toBe('v1/components/schemas')
  })

  it('shows a $ref method with its reference, and a document without methods says so', async () => {
    // Act
    const view = await render({ openrpc: '1.4.0', methods: [{ $ref: '#/components/methods/ping' }] })

    // Assert
    expect(view.find('section.bo-method').attributes('id')).toBe('v1/method-ref/0/ping')
    expect(view.text()).toContain('#/components/methods/ping')
    expect(view.find('.bo-kicker').text()).toContain('1 method')
    expect(view.find('.bo-servers').exists()).toBe(false)

    wrapper!.unmount()
    const empty = await render({ openrpc: '1.4.0', methods: [] })
    expect(empty.text()).toContain('This document has no methods.')
    // Without an info title the source's name titles the document.
    expect(empty.find('.bo-title').text()).toBe('v1')
  })

  it('reports the section that scrolls into view to Scalar', async () => {
    // Arrange
    const observers: { callback: IntersectionObserverCallback; targets: Element[] }[] = []
    vi.stubGlobal(
      'IntersectionObserver',
      class {
        targets: Element[] = []
        constructor(callback: IntersectionObserverCallback) {
          observers.push({ callback, targets: this.targets })
        }
        observe(target: Element) {
          this.targets.push(target)
        }
        disconnect() {}
      },
    )
    const emit = vi.fn()

    try {
      // Act
      await render(calculator, { eventBus: { emit } })
      const observer = observers.at(-1)!
      observer.callback(
        [
          { target: observer.targets[1]!, isIntersecting: true },
          { target: observer.targets[0]!, isIntersecting: false },
        ] as unknown as IntersectionObserverEntry[],
        {} as IntersectionObserver,
      )

      // Assert
      expect(emit).toHaveBeenCalledWith('intersecting:nav-item', { id: 'v1/method/subtract' })
    } finally {
      vi.unstubAllGlobals()
    }
  })
})
