<script setup lang="ts">
import { computed } from 'vue'
import { specLabel, type SpecFamily } from '../helpers/target-spec'
import { VALUE_KIND_ORDER, type ValueKindName } from '../helpers/value-kind'
import type { WorkflowLayout, WorkflowView } from '../helpers/workflow-graph'

/**
 * Explains the colored spec markers on the overview's step boxes, and the workflow nodes and retry
 * arrows when the overview has them; renders nothing when there is nothing to explain.
 */
const props = defineProps<{ layout: WorkflowLayout; view?: WorkflowView }>()

/** The specs the steps target, in a fixed order. */
const families = computed((): SpecFamily[] => {
  const used = new Set(
    props.layout.nodes.map((node) => node.spec).filter(Boolean),
  )
  return (['openapi', 'asyncapi', 'arazzo'] as const).filter((family) =>
    used.has(family),
  )
})

/** The other marks a reader meets in the overview, listed only when it uses them. */
const workflowNodes = computed(() =>
  props.layout.nodes.some((node) => node.kind === 'workflow'),
)
const expandable = computed(() =>
  props.layout.nodes.some((node) => node.expandable),
)
const returns = computed(() =>
  props.layout.edges.some((edge) => edge.kind === 'return'),
)
const pages = computed(() => props.view === 'pages')
const dataFlow = computed(() => props.view === 'data')
const pageBands = computed(
  () => pages.value && (props.layout.bands ?? []).some((band) => band.pageId),
)
const noPageBands = computed(
  () => pages.value && (props.layout.bands ?? []).some((band) => !band.pageId),
)
/** An end node names its page, or (when its arrows land on different pages) each arrow names its own. */
const landsOnPage = (kind: 'success' | 'failure'): boolean =>
  props.layout.nodes.some((node) => node.kind === kind && node.page) ||
  props.layout.edges.some(
    (edge) =>
      edge.page &&
      props.layout.nodes.some(
        (node) => node.id === edge.to && node.kind === kind,
      ),
  )
/** The kinds of the values the Data flow arrows tag, in a fixed order, each with what its tag means. */
const valueKinds = computed(() => {
  const used = new Set(
    props.layout.edges.flatMap((edge) =>
      (edge.labelParts ?? []).flatMap((part) => (part.kind ? [part.kind] : [])),
    ),
  )
  return VALUE_KIND_ORDER.filter((kind) => used.has(kind))
})
const KIND_LEGEND: Record<ValueKindName, string> = {
  'input': 'input: workflow input',
  'body': 'body: HTTP response body',
  'header': 'header: HTTP response header',
  'http': 'HTTP: status code, URL, method or request',
  'payload': 'payload: message payload',
  'message-header': 'kafka header, sqs header…: message header, by protocol',
}
const successPage = computed(() => pages.value && landsOnPage('success'))
const failurePages = computed(() => pages.value && landsOnPage('failure'))

const name = (family: SpecFamily): string =>
  family === 'arazzo' ? 'Workflow' : specLabel({ family, version: undefined })
</script>

<template>
  <ul
    v-if="
      families.length || workflowNodes || pageBands || noPageBands || dataFlow
    "
    aria-label="Specs the steps target"
    class="ba-diagram-legend">
    <li
      v-for="family in families"
      :key="family">
      <span
        class="ba-diagram-legend-swatch"
        :class="`ba-spec-${family}`" />
      {{ name(family) }}
    </li>
    <li v-if="workflowNodes">
      <span class="ba-diagram-legend-workflow" />
      Workflow call<template v-if="expandable"> (+ shows its steps)</template>
    </li>
    <li v-if="dataFlow">
      <span class="ba-diagram-legend-data" />
      Workflow inputs / outputs
    </li>
    <li v-if="dataFlow">
      <span
        class="ba-diagram-legend-line"
        style="
          --ba-line-color: var(--scalar-color-3);
          border-top-style: solid;
        " />
      Values passed (named on the arrow; ⓘ shows what flows)
    </li>
    <li
      v-for="kind in valueKinds"
      :key="kind">
      <span
        class="ba-diagram-legend-swatch"
        :class="`ba-flow-kind-${kind}`" />
      {{ KIND_LEGEND[kind] }}
    </li>
    <li v-if="pageBands">
      <span class="ba-diagram-legend-band" />
      Page the user is on
    </li>
    <li v-if="noPageBands">
      <span class="ba-diagram-legend-band ba-diagram-legend-band-none" />
      No page
    </li>
    <li v-if="successPage">
      <span class="ba-diagram-legend-end ba-diagram-legend-end-success">✓</span>
      Page reached on success
    </li>
    <li v-if="failurePages">
      <span class="ba-diagram-legend-end ba-diagram-legend-end-failure" />
      Page shown when it fails
    </li>
    <li v-if="returns">
      <span
        class="ba-diagram-legend-line"
        style="--ba-line-color: var(--scalar-color-orange, #d97706)" />
      Back after the retry
    </li>
  </ul>
</template>
