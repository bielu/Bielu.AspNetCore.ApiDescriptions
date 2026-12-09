<script setup lang="ts">
import { computed } from 'vue'

import type { CallOutcome } from '../../helpers/jsonrpc-transport'

/** What the last call came to: its result, its error (code, message, data), or why there was no answer. */
const props = defineProps<{ outcome: CallOutcome }>()

const json = (value: unknown) => JSON.stringify(value, null, 2) ?? String(value)

const heading = computed(() => {
  switch (props.outcome.kind) {
    case 'result':
      return 'Result'
    case 'error':
      return `Error ${props.outcome.error.code}`
    case 'sent':
      return 'Notification sent'
    default:
      return 'No response'
  }
})

const tone = computed(() =>
  props.outcome.kind === 'result' || props.outcome.kind === 'sent'
    ? 'border-l-green'
    : 'border-l-red',
)
</script>

<template>
  <div
    class="bo-console-response mt-3"
    :data-kind="outcome.kind">
    <div class="mb-1.5 flex flex-wrap items-center gap-2 text-xs">
      <span
        class="bielu-pill"
        :class="
          outcome.kind === 'result' || outcome.kind === 'sent'
            ? 'bg-green/18 text-green'
            : 'bg-red/18 text-red'
        "
        >{{ heading }}</span
      >
      <span class="bo-console-timing text-c-3"
        >{{ outcome.durationMs }} ms</span
      >
      <span
        v-if="outcome.status !== undefined"
        class="text-c-3"
        >HTTP {{ outcome.status }}</span
      >
    </div>
    <pre
      v-if="outcome.kind === 'result'"
      class="bielu-result"
      :class="tone"
      >{{ json(outcome.result) }}</pre>
    <div
      v-else-if="outcome.kind === 'error'"
      class="bielu-result"
      :class="tone">
      <div class="bo-console-error-message font-medium">
        {{ outcome.error.message }}
      </div>
      <template v-if="outcome.error.data !== undefined">
        <div class="mt-2 bielu-caption">Data</div>
        <pre class="m-0 whitespace-pre-wrap">{{
          json(outcome.error.data)
        }}</pre>
      </template>
    </div>
    <p
      v-else-if="outcome.kind === 'sent'"
      class="m-0 text-sm text-c-3">
      The server sends nothing back for a notification.
    </p>
    <div
      v-else
      class="bielu-result"
      :class="tone">
      <div class="bo-console-failure">{{ outcome.message }}</div>
      <pre
        v-if="outcome.body"
        class="m-0 mt-2 whitespace-pre-wrap text-c-3"
        >{{ outcome.body }}</pre>
    </div>
  </div>
</template>
