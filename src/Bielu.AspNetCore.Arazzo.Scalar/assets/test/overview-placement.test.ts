// @vitest-environment happy-dom
import { mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import ArazzoWorkflow from '../src/components/ArazzoWorkflow.vue'
import type { ArazzoDocument, ArazzoWorkflow as Workflow } from '../src/types'

const workflow: Workflow = {
  workflowId: 'update',
  steps: [{ stepId: 'list', operationId: 'GetAllBanks' }, { stepId: 'get', operationId: 'GetBank' }],
}
const document: ArazzoDocument = { arazzo: '1.1.0', workflows: [workflow] }

let wrapper: VueWrapper | undefined

afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
})

describe('the workflow overview', () => {
  it('comes before the steps in a narrow view and keeps its place beside them in a wide one', () => {
    // Arrange / Act
    wrapper = mount(ArazzoWorkflow, {
      props: {
        view: { id: 'update', workflow, steps: workflow.steps!.map((step) => ({ id: `update/${step.stepId}`, step })) },
        document,
        documents: {},
      },
    })

    // Assert
    const aside = wrapper.get('.ba-workflow-content > .ba-workflow-aside')
    expect(aside.classes()).toContain('order-first')
    expect(aside.classes()).toContain('@min-[960px]/bielu-arazzo:order-none')
    expect(aside.find('.ba-overview').exists()).toBe(true)
  })
})
