<script setup lang="ts">
import { computed } from 'vue'

import { describeUnresolved, type UnresolvedReason } from '../helpers/resolve'

/**
 * A `$ref` in the document. One the view could not follow reads as "Unresolved reference `<ref>`", in place of
 * what it stood for, so it is never silently dropped. A followed one links to its component's section when
 * `anchor` is given, and otherwise shows the reference as code.
 */
const props = defineProps<{
  reference: string
  /** Why the reference could not be followed; set only for an unresolved one. */
  reason?: UnresolvedReason
  /** The id of the component's section to link to. */
  anchor?: string
  /** The link's text; the reference itself by default. */
  label?: string
}>()

const tooltip = computed(() =>
  props.reason ? describeUnresolved(props.reason) : props.reference,
)

/** Scrolls to the component's section, which is on the same page, without changing Scalar's route. */
const scrollToAnchor = () =>
  props.anchor &&
  document
    .getElementById(props.anchor)
    ?.scrollIntoView({ behavior: 'smooth', block: 'start' })
</script>

<template>
  <span
    v-if="reason"
    class="bo-unresolved"
    :data-reason="reason"
    role="note"
    :title="tooltip"
    >Unresolved reference <code>{{ reference }}</code></span
  >
  <a
    v-else-if="anchor"
    class="bo-ref-link"
    :href="`#${anchor}`"
    :title="tooltip"
    @click.prevent="scrollToAnchor"
    ><code>{{ label ?? reference }}</code></a
  >
  <code
    v-else
    class="bo-ref"
    :title="tooltip"
    >{{ label ?? reference }}</code
  >
</template>
