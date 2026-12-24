// @vitest-environment happy-dom
import { mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import ArazzoStepView from '../src/components/ArazzoStep.vue'
import type { ArazzoDocument, ArazzoStep } from '../src/types'

const bankApi = {
  openapi: '3.1.0',
  info: { title: 'Bank API' },
  'x-scalar-original-source-url': 'https://app.test/openapi.json',
  paths: {
    '/banks/{id}': {
      get: { operationId: 'GetBank', summary: 'Get a bank', description: 'Get a bank in the Netherlands.' },
      delete: { operationId: 'DeleteBank' },
    },
  },
}

const arazzo: ArazzoDocument = {
  arazzo: '1.1.0',
  info: { title: 'Bank workflows', version: '1.0.0' },
  sourceDescriptions: [{ name: 'bank', url: 'https://app.test/openapi.json', type: 'openapi' }],
  workflows: [],
}

const documents = { bank: bankApi }

const mountStep = (step: ArazzoStep) => mount(ArazzoStepView, { props: { id: `doc/step/${step.stepId}`, step, document: arazzo, documents } })

describe('the target meta line of a step', () => {
  beforeEach(() => {
    vi.stubGlobal('location', { href: 'https://app.test/scalar/' })
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it("shows the operation's summary in place of its operationId, which becomes the summary's tooltip", () => {
    // Arrange
    const wrapper = mountStep({ stepId: 'getBank', operationId: 'GetBank' })

    // Act
    const meta = wrapper.find('.ba-target-meta')
    const summary = meta.find('.ba-target-meta-summary')

    // Assert
    expect(summary.text()).toBe('Get a bank')
    expect(summary.attributes('title')).toBe('GetBank')
    expect(meta.find('code').exists()).toBe(false)
    expect(meta.text()).toContain('Bank API')
    // Not repeated on a line of its own; the longer description still follows.
    expect(wrapper.findAll('.ba-target-summary').map((node) => node.text())).toEqual(['Get a bank in the Netherlands.'])
  })

  it('keeps the operationId when the operation has no summary', () => {
    // Arrange
    const wrapper = mountStep({ stepId: 'deleteBank', operationId: 'DeleteBank' })

    // Act
    const meta = wrapper.find('.ba-target-meta')

    // Assert
    expect(meta.find('code').text()).toBe('DeleteBank')
    expect(meta.find('.ba-target-meta-summary').exists()).toBe(false)
    expect(wrapper.findAll('.ba-target-summary')).toHaveLength(0)
  })
})
