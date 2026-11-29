<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'

import {
  INITIAL_PAN_ZOOM,
  panBy as movedBy,
  panZoomForKey,
  type PanZoomState,
  zoomAt,
} from './pan-zoom'

/**
 * The box a diagram is drawn in: it sizes the drawing to the box, and lets the reader pan (drag, arrow keys) and zoom
 * (wheel, `+`/`-`) it, with a double-click or `0` to go back. The drawing is the default slot, which gets the scale
 * it is drawn at and the size that makes (`sizeStyle`) to put on its `<svg>`.
 *
 * The scale is measured when the canvas is shown, reset, or its box changes width, and not when the drawing
 * changes, so a drawing that grows or shrinks (an expanded group) never zooms the view the reader has set:
 * - `shrink` (the default): shrunk to the box's width, never grown, and never below `minScale`; a drawing that
 *   would be smaller is drawn at `minScale`, to be panned.
 * - `fill`: grown or shrunk to fill the box (at most twice its natural size), for a full-window view. When the
 *   whole drawing would be too small to read, it is drawn at a readable size from the top, to be panned.
 *
 * A click that ends a drag is not passed on, so dragging across a link does not follow it.
 */
const props = withDefaults(
  defineProps<{
    /** The drawing's natural width. */
    width: number
    /** The drawing's natural height. */
    height: number
    /** How the drawing is sized to the box. */
    mode?: 'shrink' | 'fill'
    /** `shrink` only: the smallest scale the drawing is shrunk to. */
    minScale?: number
    /** What the canvas is, for screen readers; the keys it takes are added. */
    label: string
  }>(),
  { mode: 'shrink', minScale: 0 },
)

/** `fill`: below this, a drawing shrunk to fit the box has text too small to read. */
const READABLE_SCALE = 0.9

/** `fill`: how large a drawing too tall for the box is drawn, when the box is wide enough. */
const OVERFLOW_SCALE = 1.25

const viewport = ref<HTMLElement>()
const content = ref<HTMLElement>()

/** The scale the drawing is drawn at, before the reader's own zoom. */
const baseScale = ref(1)

/** `fill` only: the drawing is taller than the box at a readable size, so it starts at the top. */
const overflowing = ref(false)

const sizeStyle = computed(() => ({
  width: `${props.width * baseScale.value}px`,
  height: `${props.height * baseScale.value}px`,
}))

const innerSize = (box: HTMLElement) => {
  const style = getComputedStyle(box)
  return {
    width:
      box.clientWidth -
      parseFloat(style.paddingLeft || '0') -
      parseFloat(style.paddingRight || '0'),
    height:
      box.clientHeight -
      parseFloat(style.paddingTop || '0') -
      parseFloat(style.paddingBottom || '0'),
  }
}

const measure = () => {
  const box = viewport.value
  if (!box || !props.width || !props.height) {
    return
  }
  const { width, height } = innerSize(box)
  if (width <= 0) {
    return
  }
  if (props.mode === 'shrink') {
    baseScale.value = Math.max(Math.min(width / props.width, 1), props.minScale)
    return
  }
  if (height <= 0) {
    return
  }
  const whole = Math.min(width / props.width, height / props.height, 2)
  if (whole >= READABLE_SCALE) {
    baseScale.value = whole
    overflowing.value = false
    return
  }
  // Shrinking the whole drawing into the box would make it unreadable: since the reader pans down anyway, draw it
  // a little larger than its natural size where the box is wide enough (narrower only when it is not).
  baseScale.value = Math.min(width / props.width, OVERFLOW_SCALE)
  overflowing.value = props.height * baseScale.value > height
}

let observer: ResizeObserver | undefined
let observedWidth = 0
let observedHeight = 0
onMounted(() => {
  measure()
  if (typeof ResizeObserver !== 'undefined' && viewport.value) {
    observedWidth = viewport.value.clientWidth
    observedHeight = viewport.value.clientHeight
    observer = new ResizeObserver(() => {
      // In `shrink` mode only a change of the box's width (a resized window) rescales: the box growing taller
      // around a larger drawing does not. In `fill` mode the box is the window, so its height counts too, or a
      // shorter window would clip a drawing scaled to the old height.
      const width = viewport.value?.clientWidth ?? 0
      const height = viewport.value?.clientHeight ?? 0
      if (
        width !== observedWidth ||
        (props.mode === 'fill' && height !== observedHeight)
      ) {
        observedWidth = width
        observedHeight = height
        measure()
      }
    })
    observer.observe(viewport.value)
  }
})
onBeforeUnmount(() => observer?.disconnect())

const panZoom = ref<PanZoomState>({ ...INITIAL_PAN_ZOOM })
const dragging = ref(false)
let dragPointerId: number | undefined
let lastPointer = { x: 0, y: 0 }
let moved = false

/** Back to the measured scale, unpanned and unzoomed. */
const resetView = () => {
  panZoom.value = { ...INITIAL_PAN_ZOOM }
  measure()
}

/** Pans the view by `dx`, `dy` screen pixels: to keep a part of a drawing that moved under the pointer. */
const panBy = (dx: number, dy: number) => {
  panZoom.value = movedBy(panZoom.value, dx, dy)
}

defineExpose({
  resetView,
  /**
   * Measures the scale again, keeping the reader's pan and zoom: for when another drawing is put in its place
   * (a change of view), which the scale measured for the last one may not fit.
   */
  remeasure: measure,
  panBy,
  /** The drawn `<svg>`, for export. */
  svg: (): SVGSVGElement | undefined =>
    content.value?.querySelector('svg') ?? undefined,
})

const onWheel = (event: WheelEvent) => {
  event.preventDefault()
  const bounds = viewport.value?.getBoundingClientRect()
  const pivot = bounds
    ? { x: event.clientX - bounds.left, y: event.clientY - bounds.top }
    : { x: 0, y: 0 }
  panZoom.value = zoomAt(panZoom.value, event.deltaY < 0 ? 'in' : 'out', pivot)
}

const onPointerDown = (event: PointerEvent) => {
  if (event.button !== 0) {
    return
  }
  dragging.value = true
  moved = false
  dragPointerId = event.pointerId
  lastPointer = { x: event.clientX, y: event.clientY }
}

const onPointerMove = (event: PointerEvent) => {
  if (!dragging.value || event.pointerId !== dragPointerId) {
    return
  }
  const dx = event.clientX - lastPointer.x
  const dy = event.clientY - lastPointer.y
  if (!moved && Math.abs(dx) + Math.abs(dy) < 3) {
    return
  }
  if (!moved) {
    // Capture only once this is a drag, so a plain click still reaches what it landed on.
    moved = true
    viewport.value?.setPointerCapture(event.pointerId)
  }
  lastPointer = { x: event.clientX, y: event.clientY }
  panBy(dx, dy)
}

const stopDragging = (event: PointerEvent) => {
  if (event.pointerId === dragPointerId) {
    dragging.value = false
    dragPointerId = undefined
  }
}

/** The click that ends a drag stops here, before it reaches a link in the drawing. */
const onClickCapture = (event: MouseEvent) => {
  if (moved) {
    moved = false
    event.stopPropagation()
    event.preventDefault()
  }
}

/** Arrow keys pan, `+`/`-` zoom around the middle, `0` resets. */
const onKeydown = (event: KeyboardEvent) => {
  if (event.altKey || event.ctrlKey || event.metaKey) {
    return
  }
  const bounds = viewport.value?.getBoundingClientRect()
  const center = bounds
    ? { x: bounds.width / 2, y: bounds.height / 2 }
    : { x: 0, y: 0 }
  const next = panZoomForKey(panZoom.value, event.key, center)
  if (next) {
    event.preventDefault()
    panZoom.value = next
  }
}
</script>

<template>
  <div
    ref="viewport"
    :aria-label="`${label}. Arrow keys pan, plus and minus zoom, 0 resets.`"
    class="bielu-graph-canvas"
    :class="{ 'bielu-graph-canvas-dragging': dragging }"
    role="group"
    tabindex="0"
    @click.capture="onClickCapture"
    @dblclick="resetView"
    @keydown="onKeydown"
    @pointercancel="stopDragging"
    @pointerdown="onPointerDown"
    @pointermove="onPointerMove"
    @pointerup="stopDragging"
    @wheel="onWheel">
    <div
      ref="content"
      class="bielu-graph-canvas-content"
      :class="{
        'bielu-graph-canvas-fill': mode === 'fill',
        'bielu-graph-canvas-top': mode === 'fill' && overflowing,
      }"
      :style="{
        transform: `translate(${panZoom.x}px, ${panZoom.y}px) scale(${panZoom.scale})`,
      }">
      <slot
        :scale="baseScale"
        :sizeStyle="sizeStyle" />
    </div>
  </div>
</template>
