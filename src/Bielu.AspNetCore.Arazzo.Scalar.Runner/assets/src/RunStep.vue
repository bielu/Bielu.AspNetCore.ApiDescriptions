<script setup lang="ts">
import { computed, ref, watch } from 'vue'

import {
  formatDuration,
  formatValue,
} from '@bielu/scalar-arazzo/helpers/format'
import type { StepRun } from './engine'

/** One step of a run: its status, and what it sent, got back, checked and passed on. */
const props = defineProps<{
  step: StepRun
  /** The time, ticking while the run goes, so a running step shows how long it has taken so far. */
  now: number
  /** Hides a secret (a password input, a token in a header) in what is shown. */
  mask: (value: unknown) => unknown
}>()

const open = ref(false)
// Why the run stopped should not need a click.
watch(
  () => props.step.status,
  (status) => {
    if (status === 'failed') {
      open.value = true
    }
  },
)

const active = computed(
  () => props.step.status === 'running' || props.step.status === 'waiting',
)

const duration = computed(() => {
  const { startedAt, durationMs } = props.step
  if (startedAt === undefined) {
    return ''
  }
  const elapsed = durationMs ?? Math.max(0, props.now - startedAt)
  return elapsed < 1000
    ? formatDuration(Math.round(elapsed))
    : `${(elapsed / 1000).toFixed(1)} s`
})

const mark = computed(
  () => ({ succeeded: '✓', failed: '✕' })[props.step.status as string] ?? '',
)

/** The headers and query parameters credentials went in, which an API key may name anything. */
const secrets = computed(() => props.step.exchange?.auth?.secrets ?? [])
const sentHeaders = computed(() => {
  const header = props.step.exchange?.request?.header
  return (
    header &&
    Object.fromEntries(
      Object.entries(header).map(([name, value]) => [
        name,
        secrets.value.includes(name) && name.toLowerCase() !== 'authorization'
          ? '••••••'
          : value,
      ]),
    )
  )
})
const sentUrl = computed(() => {
  const [base, query] = (props.step.exchange?.url ?? '').split('?')
  return query
    ? `${base}?${query
        .split('&')
        .map((pair) => {
          const name = pair.split('=')[0]!
          return secrets.value.includes(
            new URLSearchParams(pair).keys().next().value ?? '',
          )
            ? `${name}=••••••`
            : pair
        })
        .join('&')}`
    : base
})

/** The parts of the exchange there is something to show of. */
const sections = computed(() => {
  const { exchange, outputs } = props.step
  const filled = (value: unknown) =>
    value !== undefined &&
    value !== '' &&
    !(value && typeof value === 'object' && !Object.keys(value).length)
  return [
    {
      title: exchange?.method
        ? `Request · ${exchange.method} ${sentUrl.value}`
        : 'Request',
      parts: [
        { name: 'Headers', value: sentHeaders.value },
        { name: 'Body', value: exchange?.request?.body },
      ],
    },
    {
      title: `Response · ${exchange?.statusCode}`,
      parts: [
        { name: 'Headers', value: exchange?.response?.header },
        { name: 'Body', value: exchange?.response?.body },
      ],
    },
    {
      title: 'Message',
      parts: [
        { name: 'Headers', value: exchange?.message?.header },
        { name: 'Payload', value: exchange?.message?.payload },
      ],
    },
    { title: 'Outputs', parts: [{ name: '', value: outputs }] },
  ]
    .map((section) => ({
      ...section,
      parts: section.parts
        .filter((part) => filled(part.value))
        .map((part) => ({
          name: part.name,
          text: formatValue(props.mask(part.value)),
        })),
    }))
    .filter((section) => section.parts.length)
})

const hasDetails = computed(
  () =>
    sections.value.length > 0 ||
    props.step.criteria.length > 0 ||
    props.step.missing.length > 0,
)
</script>

<template>
  <li
    class="bar-step border-b border-b-border px-4 py-2.5 last:border-b-0"
    :class="{ 'bg-b-2': active }"
    :data-status="step.status"
    :data-step="step.path"
    :style="{ paddingLeft: `${16 + step.depth * 24}px` }">
    <div class="flex items-center gap-2.5">
      <span
        aria-hidden="true"
        class="bar-mark"
        :class="`bar-mark-${step.status}`"
        >{{ mark }}</span
      >
      <button
        :aria-expanded="open"
        class="bar-step-toggle flex min-w-0 flex-1 cursor-pointer flex-wrap items-baseline gap-x-2 border-0 bg-transparent p-0 text-left text-sm text-c-1 disabled:cursor-default"
        :disabled="!hasDetails"
        type="button"
        @click="open = !open">
        <span class="font-medium">{{ step.stepId }}</span>
        <code class="font-code text-xs text-c-2">{{ step.label }}</code>
        <span
          v-if="step.attempt > 1"
          class="text-xs text-c-3"
          >attempt {{ step.attempt }}</span
        >
      </button>
      <span
        v-if="step.exchange?.statusCode"
        class="bar-status-code font-code text-xs"
        :class="step.exchange.statusCode < 400 ? 'text-green' : 'text-red'"
        >{{ step.exchange.statusCode }}</span
      >
      <span
        v-if="step.exchange?.auth?.schemes.length"
        class="bar-auth rounded border border-border px-1.5 text-xs text-c-2"
        title="Sent with the credentials entered under Authentication"
        >{{ step.exchange.auth.schemes.join(' + ') }}</span
      >
      <span class="text-xs text-c-3">{{ duration || step.status }}</span>
    </div>
    <p
      v-if="step.activity"
      class="bar-activity m-0 mt-1 ml-7.5 text-xs text-c-2">
      {{ step.activity }}
    </p>
    <!-- What the run waits for the reader to say, after this step. -->
    <slot />
    <p
      v-if="step.error"
      class="bar-error m-0 mt-1 ml-7.5 text-xs text-red">
      {{ step.error }}
    </p>
    <p
      v-if="step.exchange?.auth?.missing && step.status === 'failed'"
      class="bar-auth-missing m-0 mt-1 ml-7.5 text-xs text-orange">
      Sent without credentials: it asks for
      {{ step.exchange.auth.missing.join(' or ') }}. Fill it in under
      Authentication.
    </p>
    <p
      v-if="step.action"
      class="m-0 mt-1 ml-7.5 text-xs text-c-3">
      Then: {{ step.action }}
    </p>
    <div
      v-if="open && hasDetails"
      class="bar-details mt-2 ml-7.5 flex flex-col gap-2.5">
      <ul
        v-if="step.criteria.length"
        class="m-0 list-none p-0 text-xs">
        <li
          v-for="(criterion, index) in step.criteria"
          :key="index"
          :class="criterion.met ? 'text-green' : 'text-red'">
          {{ criterion.met ? '✓' : '✕' }}
          <code class="font-code">{{ criterion.condition }}</code>
          <template v-if="criterion.error"> ({{ criterion.error }})</template>
        </li>
      </ul>
      <p
        v-if="step.missing.length"
        class="m-0 text-xs text-orange">
        No value for {{ step.missing.join(', ') }}
      </p>
      <div
        v-for="section in sections"
        :key="section.title">
        <div class="bielu-caption break-all normal-case">
          {{ section.title }}
        </div>
        <template
          v-for="part in section.parts"
          :key="part.name">
          <details
            v-if="part.name === 'Headers'"
            class="mt-1 text-xs text-c-2">
            <summary class="cursor-pointer">Headers</summary>
            <pre class="bielu-result border-l-c-3">{{ part.text }}</pre>
          </details>
          <pre
            v-else
            class="bielu-result mt-1 max-h-72 overflow-auto border-l-c-3"
            >{{ part.text }}</pre>
        </template>
      </div>
    </div>
  </li>
</template>
