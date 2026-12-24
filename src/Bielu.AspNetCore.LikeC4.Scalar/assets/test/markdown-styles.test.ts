// @vitest-environment happy-dom
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import LikeC4Document from '../src/components/LikeC4Document.vue'
import { traverseLikeC4Model } from '../src/helpers/navigation'
import shopJson from './fixtures/shop.likec4.json'
import type { LikeC4Model } from '../src/types'

const shop = shopJson as unknown as LikeC4Model

/** Every component template, as source text. */
const components = import.meta.glob<string>('../src/components/*.vue', { query: '?raw', import: 'default', eager: true })

let wrapper: VueWrapper | undefined
afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
})

describe('Markdown blocks', () => {
  it("render inside Scalar's markdown class, which styles lists, headings and tables", async () => {
    // Act
    wrapper = mount(LikeC4Document, {
      attachTo: globalThis.document.body,
      props: {
        document: shop,
        documentName: 'architecture',
        navigation: traverseLikeC4Model({ documentId: 'architecture', document: shop as unknown as Record<string, unknown> }),
      },
    })
    await flushPromises()

    // Assert
    const blocks = wrapper.findAll('.bl-markdown')
    expect(blocks.length).toBeGreaterThan(0)
    expect(blocks.filter((block) => !block.classes().includes('markdown'))).toEqual([])
  })

  it("give every bl-markdown block in the templates Scalar's markdown class", () => {
    // Act
    const missing = Object.entries(components).flatMap(([file, source]) =>
      [...source.matchAll(/class="([^"]*\bbl-markdown\b[^"]*)"/g)]
        .filter(([, classes]) => !classes.split(/\s+/).includes('markdown'))
        .map(([match]) => `${file}: ${match}`),
    )

    // Assert
    expect(missing).toEqual([])
  })
})
