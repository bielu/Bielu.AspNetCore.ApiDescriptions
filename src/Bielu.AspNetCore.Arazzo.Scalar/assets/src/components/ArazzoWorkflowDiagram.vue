<script setup lang="ts">
import { roundedPolylinePath } from '@bielu/scalar-graph'
import GraphCanvas from '@bielu/scalar-graph/GraphCanvas.vue'
import { computed, nextTick, ref, useId, watch } from 'vue'
import { expandStepEvent, STEP_REVEAL_EVENT } from '../helpers/navigation'
import { specLabel } from '../helpers/target-spec'
import {
  type LaidOutEdge,
  type LaidOutNode,
  BAND_CHAR_WIDTH,
  BAND_LABEL_HEIGHT,
  FLOW_ICON_ROOM,
  GROUP_LABEL_HEIGHT,
  GROUP_LABEL_INSET,
  retryBadge,
  retryBadgeWidth,
  SPEC_MARKER_WIDTH,
  WORKFLOW_TOGGLE_WIDTH,
  truncateLabel,
  type WorkflowLayout,
} from '../helpers/workflow-graph'
import ArazzoArrowMarker from './ArazzoArrowMarker.vue'

/**
 * Draws a laid-out workflow graph as SVG, in a GraphCanvas. Colors come from Scalar's theme variables, so the
 * diagram follows light and dark mode without re-rendering. Drag to pan, wheel to zoom, double-click to
 * reset; clicking a step scrolls to it. A workflow node's +/− button shows or hides that workflow's steps
 * (the parent keeps which are shown, so the inline and the expanded diagram agree).
 */
const props = defineProps<{
  layout: WorkflowLayout
  /** workflowId → stepId → the id of that step's section, for every workflow of the document, so a box opens its step. */
  stepSectionIds: Record<string, Record<string, string>>
  /** The workflow drawn: its top-level boxes are its steps. */
  workflowId: string
  /**
   * Grow the diagram to fill its box (up to twice its natural size), as the expanded view does. Inline, it
   * shrinks to the box's width and never grows. Either way the scale is measured when the view is shown, reset,
   * or its box changes width, not when the graph changes, so expanding or collapsing a workflow never zooms the
   * view the reader has set.
   */
  fit?: boolean
  /** stepId → what looks wrong in that step of this workflow, marked on its box. */
  problems?: Record<
    string,
    { severity: 'error' | 'warning'; count: number; messages: string[] }
  >
  /** stepId → how far a run of this workflow is with that step, coloured on its box. */
  runStatuses?: Record<string, string>
}>()

/** The problems of a top-level step box; a step of an expanded workflow is checked in that workflow's own section. */
const problemsOf = (node: LaidOutNode) =>
  !node.group && node.stepId ? props.problems?.[node.stepId] : undefined

const runStatusOf = (node: LaidOutNode) =>
  !node.group && node.stepId ? props.runStatuses?.[node.stepId] : undefined

const emit = defineEmits<{
  /** A workflow node's +/− was used: show or hide the steps of the workflow it invokes. */
  toggleWorkflow: [nodeId: string]
  /** A step box was used to open its step, so a full-screen view can get out of the way. */
  openStep: [stepId: string]
  /** Data flow view: an arrow's label was used to show what the values it carries look like. */
  openFlow: [edge: LaidOutEdge]
}>()

/** Opens the details of a Data flow arrow (the canvas keeps the click that ends a drag from getting here). */
const openFlow = (edge: LaidOutEdge) => {
  if (edge.values?.length) {
    emit('openFlow', edge)
  }
}

const onFlowKeydown = (event: KeyboardEvent, edge: LaidOutEdge) => {
  if (event.key === 'Enter' || event.key === ' ') {
    event.preventDefault()
    emit('openFlow', edge)
  }
}

const markerPrefix = `ba-arrow-${useId()}`

const canvas = ref<InstanceType<typeof GraphCanvas>>()

/** The rendered `<svg>`, for export. */
const svgElement = ref<SVGSVGElement>()

/** The workflow node just toggled and where it was on screen, so the relaid-out graph can be moved back under it. */
let anchor: { id: string; left: number; top: number } | undefined

const nodeElement = (id: string): Element | null | undefined =>
  svgElement.value?.querySelector(
    `[data-node-id="${id.replace(/["\\]/g, '\\$&')}"]`,
  )

watch(
  () => props.layout,
  () => {
    const pending = anchor
    anchor = undefined
    const after = pending && nodeElement(pending.id)?.getBoundingClientRect()
    if (pending && after) {
      canvas.value?.panBy(pending.left - after.left, pending.top - after.top)
    }
  },
  { flush: 'post' },
)

defineExpose({
  resetView: () => canvas.value?.resetView(),
  /**
   * Measures the scale again, keeping the reader's pan and zoom: for when another graph is drawn in its place (a
   * change of view), which the scale measured for the last one may not fit.
   */
  remeasure: () => canvas.value?.remeasure(),
  svg: () => svgElement.value,
})

const onNodeKeydown = (event: KeyboardEvent, node: LaidOutNode) => {
  if (event.key === 'Enter' || event.key === ' ') {
    event.preventDefault()
    event.stopPropagation()
    openStep(node)
  }
}

const toggleWorkflow = (node: LaidOutNode) => {
  if (node.expandable) {
    const before = nodeElement(node.id)?.getBoundingClientRect()
    anchor = before
      ? { id: node.id, left: before.left, top: before.top }
      : undefined
    emit('toggleWorkflow', node.id)
  }
}

const onToggleKeydown = (event: KeyboardEvent, node: LaidOutNode) => {
  if (event.key === 'Enter' || event.key === ' ') {
    event.preventDefault()
    event.stopPropagation()
    toggleWorkflow(node)
  }
}

/**
 * The section of the step a box stands for: a top-level box's step is in this workflow, a box inside an expanded
 * workflow's group is a step of that workflow, which has its own section on the page. Keyed by workflow, so two
 * workflows with a step of the same id never mix.
 */
const sectionOf = (node: LaidOutNode): string | undefined => {
  if (!node.stepId) {
    return undefined
  }
  const group = node.group
    ? props.layout.groups.find((candidate) => candidate.id === node.group)
    : undefined
  // A workflow of another Arazzo document has no step sections on this page.
  if (group?.documentName) {
    return undefined
  }
  const workflowId = node.group ? group?.workflowId : props.workflowId
  return workflowId
    ? props.stepSectionIds[workflowId]?.[node.stepId]
    : undefined
}

const isStepLink = (node: LaidOutNode): boolean =>
  (node.kind === 'step' || node.kind === 'workflow') && Boolean(sectionOf(node))

/** A workflow an action invokes has no step to open: the box itself toggles it. */
const opensByToggling = (node: LaidOutNode): boolean =>
  node.kind === 'workflow' && !isStepLink(node) && Boolean(node.expandable)

const onNodeClick = (node: LaidOutNode) =>
  opensByToggling(node) ? toggleWorkflow(node) : openStep(node)

/** An arrow label's tooltip: the action it stands for, the page it lands on, and the whole label when it is shortened. */
const edgeTitle = (edge: LaidOutEdge): string | undefined =>
  [edge.action, (edge.page || edge.fullLabel) && (edge.fullLabel ?? edge.label)]
    .filter(Boolean)
    .join(': ') || undefined

/** A box's title (with the technical id behind a Pages label), then the retries of the step itself, one per line. */
const nodeTitle = (node: LaidOutNode): string | undefined => {
  const problems = problemsOf(node)
  const base = [
    technicalTitle(node),
    ...(problems?.messages.map(
      (message) => `${problems.severity === 'error' ? '✕' : '!'} ${message}`,
    ) ?? []),
  ]
    .filter(Boolean)
    .join('\n')
  const title =
    node.technical && node.technical !== node.label
      ? [base, `(${node.technical})`].filter(Boolean).join(' ')
      : base
  const retries = (node.retries ?? []).map(
    (retry) =>
      `Retries itself: ${retry.label}${retry.action ? ` (${retry.action})` : ''}`,
  )
  const status = runStatusOf(node)
  const lines = [title, ...retries, status && `Run: ${status}`].filter(Boolean)
  return lines.length ? lines.join('\n') : undefined
}

const technicalTitle = (node: LaidOutNode): string | undefined => {
  if (node.kind === 'workflow') {
    const what = node.stepId
      ? `Step ${node.label} invokes workflow ${node.workflowId}`
      : `Workflow ${node.workflowId}`
    if (node.cycle) {
      return `${what} (already expanded above: not expanded again)`
    }
    return node.expandable
      ? `${what}. ${node.expanded ? 'Hide' : 'Show'} its steps with the button.`
      : what
  }
  if (node.kind === 'data') {
    return node.id === '::inputs'
      ? "The workflow's inputs"
      : "The workflow's outputs"
  }
  if (node.kind === 'failure' && node.actions?.length) {
    return `Ends the workflow: ${node.actions.join(', ')}`
  }
  if (node.kind === 'step') {
    const go = `Go to step ${node.label}${node.spec ? ` (${specName(node.spec)})` : ''}`
    return node.explanation ? `${node.explanation}\n${go}` : go
  }
  return undefined
}

/**
 * Opens a box's step: asks the document to show its section even when a filter hides it (`STEP_REVEAL_EVENT`),
 * unfolds it, scrolls to it and moves keyboard focus to its disclosure button, so a keyboard reader lands there.
 */
const openStep = async (node: LaidOutNode) => {
  const id = sectionOf(node)
  if (!isStepLink(node) || !id) {
    return
  }
  emit('openStep', node.id)
  svgElement.value?.dispatchEvent(
    new CustomEvent(STEP_REVEAL_EVENT, {
      bubbles: true,
      detail: { sectionId: id },
    }),
  )
  await nextTick()
  const section = document.getElementById(id)
  section?.dispatchEvent(expandStepEvent())
  // The step and the workflow it belongs to open on that render; only then can it be scrolled to and focused.
  await nextTick()
  section?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  section
    ?.querySelector<HTMLElement>('.ba-step-toggle')
    ?.focus({ preventScroll: true })
}

/** A path through dagre's bend points, with each corner rounded. */
const edgePath = (edge: LaidOutEdge): string => roundedPolylinePath(edge.points)

const specName = (family: NonNullable<LaidOutNode['spec']>): string =>
  family === 'arazzo' ? 'Workflow' : specLabel({ family, version: undefined })

/** The toggle's width on the right of a workflow node; 0 for any other box. */
const toggleWidth = (node: LaidOutNode): number =>
  node.kind === 'workflow' && (node.expandable || node.cycle)
    ? WORKFLOW_TOGGLE_WIDTH
    : 0

/** The label sits between the spec marker on the left and the retry badge and toggle on the right. */
const labelX = (node: LaidOutNode): number =>
  node.x +
  (node.spec ? SPEC_MARKER_WIDTH / 2 : 0) -
  (toggleWidth(node) + retryBadgeWidth(node)) / 2

/** The retry badge's box: right of the label, left of the toggle, vertically centered. */
const retryBadgeBox = (node: LaidOutNode) => {
  const width = retryBadgeWidth(node) - 6
  return {
    x: node.x + node.width / 2 - toggleWidth(node) - width - 4,
    y: node.y - 9,
    width,
    height: 18,
  }
}

const viewBox = computed(
  () =>
    `0 0 ${Math.max(props.layout.width, 1)} ${Math.max(props.layout.height, 1)}`,
)

const label = computed(
  () =>
    `Workflow diagram: ${props.layout.nodes
      .filter((node) => node.kind === 'step' || node.kind === 'workflow')
      .map((node) => node.label)
      .join(', ')}`,
)
</script>

<template>
  <GraphCanvas
    ref="canvas"
    v-slot="{ scale, sizeStyle }"
    class="ba-diagram"
    :class="{
      'ba-diagram-grown': !fit && (layout.groups?.length ?? 0) > 0,
    }"
    :height="layout.height"
    label="Workflow overview"
    :mode="fit ? 'fill' : 'shrink'"
    :width="layout.width">
    <svg
      ref="svgElement"
      :aria-label="label"
      role="group"
      :data-scale="scale"
      :style="sizeStyle"
      :viewBox="viewBox"
      :width="layout.width"
      :height="layout.height">
      <defs>
        <ArazzoArrowMarker
          v-for="kind in ['next', 'success', 'failure', 'return', 'expand']"
          :id="`${markerPrefix}-${kind}`"
          :key="kind"
          :pathClass="`ba-diagram-arrow ba-diagram-${kind}`" />
      </defs>

      <g
        v-for="group in layout.groups ?? []"
        :key="group.id"
        class="ba-diagram-group">
        <rect
          :height="group.height"
          rx="8"
          :width="group.width"
          :x="group.x - group.width / 2"
          :y="group.y - group.height / 2" />
        <title v-if="truncateLabel(group.label) !== group.label">
          {{ group.label }}
        </title>
        <text
          dominant-baseline="central"
          :x="group.x - group.width / 2 + GROUP_LABEL_INSET"
          :y="group.y - group.height / 2 + GROUP_LABEL_HEIGHT / 2">
          {{ truncateLabel(group.label) }}
        </text>
      </g>

      <g
        v-for="band in layout.bands ?? []"
        :key="band.id"
        class="ba-diagram-band"
        :class="{ 'ba-diagram-band-none': !band.pageId }">
        <title v-if="band.pageId">
          Page {{ band.pageId }}:
          {{ [band.title, band.route].filter(Boolean).join(' · ') }}
        </title>
        <rect
          :height="band.height"
          rx="6"
          :width="band.width"
          :x="band.x - band.width / 2"
          :y="band.y - band.height / 2" />
      </g>

      <g
        v-for="(edge, index) in layout.edges"
        :key="`edge-${index}`">
        <path
          :class="`ba-diagram-edge ba-diagram-${edge.kind}`"
          :d="edgePath(edge)"
          :marker-end="`url(#${markerPrefix}-${edge.kind})`" />
        <g
          v-if="edge.label && edge.labelPosition"
          :aria-label="
            edge.values?.length
              ? `Show what flows: ${edge.fullLabel ?? edge.label}`
              : undefined
          "
          class="ba-diagram-edge-label"
          :class="{ 'ba-diagram-link': !!edge.values?.length }"
          :role="edge.values?.length ? 'button' : undefined"
          :tabindex="edge.values?.length ? 0 : undefined"
          @click="openFlow(edge)"
          @keydown="edge.values?.length && onFlowKeydown($event, edge)">
          <title v-if="edge.values?.length">
            Show what flows: {{ edge.fullLabel ?? edge.label }}
          </title>
          <title v-else-if="edgeTitle(edge)">{{ edgeTitle(edge) }}</title>
          <rect
            :height="18"
            rx="3"
            :width="edge.labelWidth"
            :x="edge.labelPosition.x - edge.labelWidth / 2"
            :y="edge.labelPosition.y - 9" />
          <text
            dominant-baseline="central"
            text-anchor="middle"
            :x="
              edge.labelPosition.x -
              (edge.values?.length ? FLOW_ICON_ROOM / 2 : 0)
            "
            :y="edge.labelPosition.y">
            <!-- A Data flow label: each value, then the tag of where it comes from in its kind's colour. -->
            <template v-if="edge.labelParts">
              <tspan
                v-for="(part, partIndex) in edge.labelParts"
                :key="partIndex"
                :class="part.kind && `ba-flow-tag ba-flow-tag-${part.kind}`">
                {{ part.text }}
              </tspan>
            </template>
            <template v-else>{{ edge.label }}</template>
          </text>
          <!-- An info icon at the label's right end: the label opens what flows along the arrow. -->
          <g
            v-if="edge.values?.length"
            aria-hidden="true"
            class="ba-diagram-flow-icon">
            <circle
              :cx="
                edge.labelPosition.x +
                edge.labelWidth / 2 -
                FLOW_ICON_ROOM / 2 -
                2
              "
              :cy="edge.labelPosition.y"
              r="5" />
            <text
              dominant-baseline="central"
              text-anchor="middle"
              :x="
                edge.labelPosition.x +
                edge.labelWidth / 2 -
                FLOW_ICON_ROOM / 2 -
                2
              "
              :y="edge.labelPosition.y + 0.5">
              i
            </text>
          </g>
        </g>
      </g>

      <!--
          Page titles go over the arrows, on a background of their own: an arrow into a band's first step crosses
          the title's line, and would otherwise run through the text.
        -->
      <g
        v-for="band in layout.bands ?? []"
        :key="`title-${band.id}`"
        class="ba-diagram-band-title"
        :class="{ 'ba-diagram-band-none': !band.pageId }">
        <rect
          :height="BAND_LABEL_HEIGHT - 2"
          rx="3"
          :width="band.label.length * BAND_CHAR_WIDTH + 8"
          :x="band.x - band.width / 2 + 4"
          :y="band.y - band.height / 2 + 2" />
        <text
          dominant-baseline="central"
          :x="band.x - band.width / 2 + 8"
          :y="band.y - band.height / 2 + BAND_LABEL_HEIGHT / 2 + 1">
          {{ band.label }}
        </text>
      </g>

      <g
        v-for="node in layout.nodes"
        :key="node.id"
        :aria-label="
          isStepLink(node)
            ? `Go to step ${node.label}${node.spec ? ` (${specName(node.spec)})` : ''}${runStatusOf(node) ? `, ${runStatusOf(node)}` : ''}`
            : undefined
        "
        :class="[
          `ba-diagram-node ba-diagram-node-${node.kind}`,
          {
            'ba-diagram-link': isStepLink(node) || opensByToggling(node),
            'ba-diagram-node-expanded': node.expanded,
            'ba-diagram-node-cycle': node.cycle,
          },
        ]"
        :data-node-id="node.id"
        :data-run-status="runStatusOf(node)"
        :role="isStepLink(node) ? 'link' : undefined"
        :tabindex="isStepLink(node) ? 0 : undefined"
        @click="onNodeClick(node)"
        @keydown="isStepLink(node) && onNodeKeydown($event, node)">
        <title v-if="nodeTitle(node)">{{ nodeTitle(node) }}</title>
        <rect
          v-if="node.kind === 'step' || node.kind === 'workflow'"
          :height="node.height"
          rx="6"
          :width="node.width"
          :x="node.x - node.width / 2"
          :y="node.y - node.height / 2" />
        <rect
          v-if="(node.kind === 'step' || node.kind === 'workflow') && node.spec"
          :class="`ba-diagram-spec ba-spec-${node.spec}`"
          :height="node.height - 2"
          rx="5"
          :width="SPEC_MARKER_WIDTH"
          :x="node.x - node.width / 2 + 1"
          :y="node.y - node.height / 2 + 1" />
        <rect
          v-if="node.kind === 'data'"
          :height="node.height"
          rx="12"
          :width="node.width"
          :x="node.x - node.width / 2"
          :y="node.y - node.height / 2" />
        <rect
          v-if="node.kind === 'success' || node.kind === 'failure'"
          :height="node.height"
          :rx="node.height / 2"
          :width="node.width"
          :x="node.x - node.width / 2"
          :y="node.y - node.height / 2" />
        <text
          dominant-baseline="central"
          text-anchor="middle"
          :x="labelX(node)"
          :y="node.subtitle ? node.y - 8 : node.y">
          {{ node.label }}
        </text>
        <text
          v-if="node.subtitle"
          class="ba-diagram-subtitle"
          dominant-baseline="central"
          text-anchor="middle"
          :x="labelX(node)"
          :y="node.y + 9">
          {{ node.subtitle }}
        </text>
        <g
          v-if="problemsOf(node)"
          class="ba-diagram-problem"
          :class="`ba-diagnostic-${problemsOf(node)!.severity}`">
          <circle
            :cx="node.x + node.width / 2 - 2"
            :cy="node.y - node.height / 2 + 2"
            r="8" />
          <text
            dominant-baseline="central"
            text-anchor="middle"
            :x="node.x + node.width / 2 - 2"
            :y="node.y - node.height / 2 + 2.5">
            {{ problemsOf(node)!.severity === 'error' ? '✕' : '!' }}
          </text>
        </g>
        <g
          v-if="retryBadge(node)"
          class="ba-diagram-retry">
          <rect
            :height="retryBadgeBox(node).height"
            rx="9"
            :width="retryBadgeBox(node).width"
            :x="retryBadgeBox(node).x"
            :y="retryBadgeBox(node).y" />
          <text
            dominant-baseline="central"
            text-anchor="middle"
            :x="retryBadgeBox(node).x + retryBadgeBox(node).width / 2"
            :y="node.y">
            {{ retryBadge(node) }}
          </text>
        </g>
        <g
          v-if="node.kind === 'workflow' && (node.expandable || node.cycle)"
          :aria-expanded="node.expandable ? node.expanded : undefined"
          :aria-label="
            node.cycle
              ? `Workflow ${node.workflowId} is already expanded above`
              : `${node.expanded ? 'Hide' : 'Show'} the steps of workflow ${node.workflowId}`
          "
          class="ba-diagram-toggle"
          :class="{ 'ba-diagram-toggle-cycle': node.cycle }"
          :role="node.expandable ? 'button' : 'img'"
          :tabindex="node.expandable ? 0 : undefined"
          @click.stop="toggleWorkflow(node)"
          @keydown="onToggleKeydown($event, node)">
          <rect
            :height="16"
            rx="4"
            :width="16"
            :x="node.x + node.width / 2 - WORKFLOW_TOGGLE_WIDTH + 1"
            :y="node.y - 8" />
          <text
            dominant-baseline="central"
            text-anchor="middle"
            :x="node.x + node.width / 2 - WORKFLOW_TOGGLE_WIDTH + 9"
            :y="node.y">
            {{ node.cycle ? '↻' : node.expanded ? '−' : '+' }}
          </text>
        </g>
      </g>
    </svg>
  </GraphCanvas>
</template>
