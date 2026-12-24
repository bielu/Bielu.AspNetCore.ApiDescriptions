// @vitest-environment happy-dom
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import OpenRpcSchema from '../src/components/OpenRpcSchema.vue'
import { describeSchema } from '../src/helpers/schema'
import calculator from './fixtures/calculator.openrpc.json'

/** Every component template, as source text. */
const components = import.meta.glob<string>('../src/components/*.vue', { query: '?raw', import: 'default', eager: true })

describe('Markdown blocks', () => {
  it('OpenRpcSchema_MarkdownDescription_RendersInsideScalarsMarkdownClass', () => {
    // Arrange
    const description = '| Operator | Meaning |\n|----------|---------|\n| `+` | Adds |'

    // Act
    const wrapper = mount(OpenRpcSchema, { props: { node: describeSchema(calculator, { type: 'string', description }) } })

    // Assert
    const block = wrapper.get('.bo-schema-description')
    expect(block.classes()).toContain('markdown')
    expect(block.text()).toContain('Adds')
  })

  it('Components_EveryBoMarkdownBlock_CarriesScalarsMarkdownClass', () => {
    // Act
    const missing = Object.entries(components).flatMap(([file, source]) =>
      [...source.matchAll(/class="([^"]*\bbo-markdown\b[^"]*)"/g)]
        .filter(([, classes]) => !classes.split(/\s+/).includes('markdown'))
        .map(([match]) => `${file}: ${match}`),
    )

    // Assert
    expect(missing).toEqual([])
  })
})
