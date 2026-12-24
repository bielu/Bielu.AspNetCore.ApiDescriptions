// @vitest-environment happy-dom
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import ArazzoSchemaProperties from '../src/components/ArazzoSchemaProperties.vue'

/** Every component template, as source text. */
const components = import.meta.glob<string>('../src/components/*.vue', { query: '?raw', import: 'default', eager: true })

describe('Markdown blocks', () => {
  it("render a description's tables inside Scalar's markdown class", () => {
    // Arrange
    const description = '### Conditional Operators\n\n| Name | Operator |\n|------|----------|\n| Equal | `=` |'

    // Act
    const wrapper = mount(ArazzoSchemaProperties, {
      props: { rows: [{ name: 'filter', type: 'string', required: false, description }] },
    })

    // Assert
    const block = wrapper.get('.ba-schema-description')
    expect(block.classes()).toContain('markdown')
    expect(block.findAll('td').map((cell) => cell.text())).toEqual(['Equal', '='])
  })

  it("give every ba-markdown block Scalar's markdown class, which styles lists, headings and tables", () => {
    // Arrange
    const sources = Object.entries(components)

    // Act
    const missing = sources.flatMap(([file, source]) =>
      [...source.matchAll(/class="([^"]*\bba-markdown\b[^"]*)"/g)]
        .filter(([, classes]) => !classes.split(/\s+/).includes('markdown'))
        .map(([match]) => `${file}: ${match}`),
    )

    // Assert
    expect(missing).toEqual([])
  })
})
