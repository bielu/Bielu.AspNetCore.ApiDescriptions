// @vitest-environment happy-dom
import GraphCanvas from '@bielu/scalar-graph/GraphCanvas.vue'
import { mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { h, nextTick } from 'vue'

// @bielu/scalar-graph's GraphCanvas, which the workflow overview and LikeC4's views are drawn in (the package has no
// test job of its own). The overview's own fitting is covered in diagram-fit.test.ts.

let box = { width: 1000, height: 800 }
let wrapper: VueWrapper | undefined

beforeEach(() => {
  box = { width: 1000, height: 800 }
  vi.spyOn(HTMLElement.prototype, 'clientWidth', 'get').mockImplementation(() => box.width)
  vi.spyOn(HTMLElement.prototype, 'clientHeight', 'get').mockImplementation(() => box.height)
})

afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
  vi.restoreAllMocks()
})

/** A canvas around an `<svg>` holding a link, which records its clicks. */
const mountCanvas = (props: Record<string, unknown>, onLinkClick = () => {}) => {
  wrapper = mount(GraphCanvas, {
    props: { label: 'Test diagram', width: 2000, height: 400, ...props },
    slots: {
      default: ({ scale, sizeStyle }: { scale: number; sizeStyle: Record<string, string> }) =>
        h('svg', { 'data-scale': scale, style: sizeStyle }, [h('g', { class: 'link', onClick: onLinkClick })]),
    },
  })
  return wrapper
}

const scale = () => Number(wrapper!.find('svg').attributes('data-scale'))

describe('GraphCanvas', () => {
  it('shrinks a drawing wider than its box to the box', async () => {
    // Act
    mountCanvas({})
    await nextTick()

    // Assert
    expect(scale()).toBe(0.5)
    expect((wrapper!.find('svg').element as SVGElement).style.width).toBe('1000px')
  })

  it('never shrinks a drawing below minScale, and never grows a narrow one', async () => {
    // Act
    mountCanvas({ minScale: 0.7 })
    await nextTick()
    const wide = scale()
    wrapper!.unmount()
    mountCanvas({ width: 400 })
    await nextTick()

    // Assert
    expect(wide).toBe(0.7)
    expect(scale()).toBe(1)
  })

  it('says how to use it to screen readers', () => {
    // Act
    mountCanvas({})

    // Assert
    expect(wrapper!.attributes('aria-label')).toBe('Test diagram. Arrow keys pan, plus and minus zoom, 0 resets.')
    expect(wrapper!.attributes('tabindex')).toBe('0')
  })

  it('pans by dragging, and keeps the click that ends a drag from the drawing', async () => {
    // Arrange
    const clicked = vi.fn()
    mountCanvas({}, clicked)
    const canvas = wrapper!.find('.bielu-graph-canvas')
    ;(canvas.element as HTMLElement).setPointerCapture = () => {}

    // Act
    await canvas.trigger('pointerdown', { button: 0, pointerId: 1, clientX: 10, clientY: 10 })
    await canvas.trigger('pointermove', { pointerId: 1, clientX: 40, clientY: 30 })
    await canvas.trigger('pointerup', { pointerId: 1 })
    await wrapper!.find('.link').trigger('click')
    await wrapper!.find('.link').trigger('click')

    // Assert: moved by the drag; the click ending it stopped, the next one let through.
    expect((wrapper!.find('.bielu-graph-canvas-content').element as HTMLElement).style.transform).toBe(
      'translate(30px, 20px) scale(1)',
    )
    expect(clicked).toHaveBeenCalledTimes(1)
  })

  it('lets a plain click through', async () => {
    // Arrange
    const clicked = vi.fn()
    mountCanvas({}, clicked)
    const canvas = wrapper!.find('.bielu-graph-canvas')

    // Act
    await canvas.trigger('pointerdown', { button: 0, pointerId: 1, clientX: 10, clientY: 10 })
    await canvas.trigger('pointerup', { pointerId: 1 })
    await wrapper!.find('.link').trigger('click')

    // Assert
    expect(clicked).toHaveBeenCalledOnce()
  })

  it('zooms with the keyboard and resets on a double-click', async () => {
    // Arrange
    mountCanvas({})
    const canvas = wrapper!.find('.bielu-graph-canvas')
    const transform = () => (wrapper!.find('.bielu-graph-canvas-content').element as HTMLElement).style.transform

    // Act
    await canvas.trigger('keydown', { key: '+' })
    const zoomed = transform()
    await canvas.trigger('dblclick')

    // Assert
    expect(zoomed).not.toBe('translate(0px, 0px) scale(1)')
    expect(transform()).toBe('translate(0px, 0px) scale(1)')
  })

  it('gives its drawn svg for export, and pans on request', async () => {
    // Arrange
    mountCanvas({})
    const exposed = wrapper!.vm as unknown as { svg: () => SVGSVGElement | undefined; panBy: (dx: number, dy: number) => void }

    // Act
    exposed.panBy(5, -5)
    await nextTick()

    // Assert
    expect(exposed.svg()).toBe(wrapper!.find('svg').element)
    expect((wrapper!.find('.bielu-graph-canvas-content').element as HTMLElement).style.transform).toBe(
      'translate(5px, -5px) scale(1)',
    )
  })
})
