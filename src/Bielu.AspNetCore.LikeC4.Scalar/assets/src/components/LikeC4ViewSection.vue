<script setup lang="ts">
import { safeName, useDiagramExport } from '@bielu/scalar-graph'
import GraphCanvas from '@bielu/scalar-graph/GraphCanvas.vue'
import { computed, ref } from 'vue'

import { renderMarkdown } from '../helpers/markdown'
import { viewTitle } from '../helpers/navigation'
import { dynamicSteps, isSequence, viewBounds } from '../helpers/view-layout'
import type { LikeC4CustomColor, LikeC4View } from '../types'
import LikeC4Diagram from './LikeC4Diagram.vue'
import LikeC4SequenceDiagram from './LikeC4SequenceDiagram.vue'

/**
 * One view of the model: its title and description, the view drawn as LikeC4 laid it out, and for a dynamic
 * view its steps in order, with their notes.
 */
const props = defineProps<{
  /** The sidebar entry id, which is also the section's id, so Scalar can scroll to it. */
  id: string
  view: LikeC4View
  customColors?: Record<string, LikeC4CustomColor>
  viewTitles: Record<string, string>
}>()

const emit = defineEmits<{ navigate: [viewId: string] }>()

const title = computed(() => viewTitle(props.view))
const description = computed(() => renderMarkdown(props.view.description))
const sequence = computed(() => isSequence(props.view))
const steps = computed(() => dynamicSteps(props.view))

/** What kind of view this is, as LikeC4 calls it. */
const kind = computed(() => {
  switch (props.view._type) {
    case 'dynamic':
      return sequence.value ? 'Dynamic view · sequence' : 'Dynamic view'
    case 'deployment':
      return 'Deployment view'
    default:
      return 'View'
  }
})

/** Room the diagrams leave around the view's bounds, so outlines and arrowheads at its edge are not clipped. */
const MARGIN = 16

/**
 * The drawing's natural size. In its canvas a view narrower than the page is drawn at that size, and a wider one
 * is shrunk to the page's width, but never below 70 %, where its text would be too small to read: from there it
 * is panned. The reader can zoom and pan any view.
 */
const size = computed(() => {
  const bounds = viewBounds(props.view)
  return {
    width: bounds.width + MARGIN * 2,
    height: bounds.height + MARGIN * 2,
  }
})

const canvas = ref<InstanceType<typeof GraphCanvas>>()

/** The export buttons' actions: the view as drawn, at its natural size. */
const { status, downloadSvg, downloadPng } = useDiagramExport({
  svg: () => canvas.value?.svg(),
  size: () => size.value,
  fileName: (extension) => `${safeName(props.view.id, 'view')}.${extension}`,
})

const opens = (viewId: string | null | undefined) =>
  viewId && viewId !== props.view.id ? props.viewTitles[viewId] : undefined
</script>

<template>
  <section
    :id="id"
    class="bl-view"
    :data-nav-id="id">
    <div class="bl-view-kicker">
      {{ kind }} · <code>{{ view.id }}</code>
    </div>
    <h2 class="bl-view-title">{{ title }}</h2>
    <div
      v-if="description"
      class="bl-markdown markdown"
      v-html="description" />
    <ul
      v-if="view.links?.length"
      class="bl-links">
      <li
        v-for="link in view.links"
        :key="link.url">
        <a
          :href="link.url"
          rel="noopener"
          target="_blank">
          {{ link.title || link.url }}
        </a>
      </li>
    </ul>

    <div class="bl-canvas-toolbar">
      <span
        aria-live="polite"
        class="bl-muted">
        {{ status }}
      </span>
      <button
        class="bl-button"
        type="button"
        @click="canvas?.resetView()">
        Reset view
      </button>
      <button
        :aria-label="`Download ${title} as SVG`"
        class="bl-button"
        type="button"
        @click="downloadSvg">
        SVG
      </button>
      <button
        :aria-label="`Download ${title} as PNG`"
        class="bl-button"
        type="button"
        @click="downloadPng">
        PNG
      </button>
    </div>
    <GraphCanvas
      ref="canvas"
      v-slot="{ sizeStyle }"
      class="bl-canvas"
      :height="size.height"
      :label="title"
      :minScale="0.7"
      :width="size.width">
      <LikeC4SequenceDiagram
        v-if="sequence"
        :customColors="customColors"
        :style="sizeStyle"
        :view="view"
        :viewTitles="viewTitles"
        @navigate="emit('navigate', $event)" />
      <LikeC4Diagram
        v-else
        :customColors="customColors"
        :style="sizeStyle"
        :view="view"
        :viewTitles="viewTitles"
        @navigate="emit('navigate', $event)" />
    </GraphCanvas>

    <ol
      v-if="steps.length"
      class="bl-steps">
      <li
        v-for="step in steps"
        :key="step.edge.id"
        :data-edge-id="step.edge.id">
        <span class="bl-step-number">{{ step.number }}</span>
        <div class="bl-step-body">
          <div class="bl-step-title">
            {{ step.edge.label || `${step.edge.source} → ${step.edge.target}` }}
            <span
              v-if="step.edge.technology"
              class="bl-muted">
              [{{ step.edge.technology }}]
            </span>
          </div>
          <div class="bl-muted">
            <code>{{ step.edge.source }}</code> →
            <code>{{ step.edge.target }}</code>
          </div>
          <div
            v-if="step.edge.notes"
            class="bl-markdown markdown"
            v-html="renderMarkdown(step.edge.notes)" />
          <button
            v-if="opens(step.edge.navigateTo)"
            class="bl-link-button"
            type="button"
            @click="emit('navigate', step.edge.navigateTo!)">
            Opens {{ opens(step.edge.navigateTo) }} →
          </button>
        </div>
      </li>
    </ol>
  </section>
</template>
