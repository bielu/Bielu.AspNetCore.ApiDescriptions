<script setup lang="ts">
import { ScalarButton } from '@scalar/components/button'
import { ScalarModal, useModal } from '@scalar/components/modal'
import { ScalarTextArea } from '@scalar/components/text-area'
import { ScalarTextInput } from '@scalar/components/text-input'
import {
  computed,
  onBeforeUnmount,
  reactive,
  ref,
  shallowRef,
  watch,
} from 'vue'

import { exampleWithCheck } from '@bielu/scalar-arazzo/helpers/example-input'
import { resolveLocalRef } from '@bielu/scalar-arazzo/helpers/extensions'
import { formatValue } from '@bielu/scalar-arazzo/helpers/format'
import { normalizeArazzoDocument } from '@bielu/scalar-arazzo/helpers/normalize'
import type {
  ArazzoDocument,
  ArazzoWorkflow,
  PluginEventBus,
  PluginNavigationEntry,
} from '@bielu/scalar-arazzo/types'
import { scalarCredentials } from './credentials'
import { runWorkflow, type RunResult, type StepRun } from './engine'
import { runProgressEvent } from '@bielu/scalar-arazzo/helpers/run-progress'
import RunStep from './RunStep.vue'
import { brokerTransport, httpTransport } from './transports'
import { workflowAuth } from './workflow-auth'

/**
 * **Run**, in a workflow's header: asks for the inputs, runs the workflow from the page and shows how far it is.
 *
 * Everything it needs comes in as props, from whoever renders the workflow (see `createArazzoRunnerPlugin`). It must
 * not import the document view's components or read anything they provide.
 */
const props = defineProps<{
  document?: ArazzoDocument
  /** Every loaded workspace document: the steps' operations and channels are in there. */
  documents?: Record<string, unknown>
  entry?: PluginNavigationEntry
  workflow?: ArazzoWorkflow
  eventBus?: PluginEventBus
  options?: Record<string, unknown>
  brokerPath?: string
}>()

const root = ref<HTMLElement>()
const modal = useModal()
const arazzo = computed(() => normalizeArazzoDocument(props.document))

type Field = {
  name: string
  type: 'text' | 'password' | 'number' | 'checkbox'
  description?: string
}

const schema = computed(
  () =>
    resolveLocalRef(arazzo.value, props.workflow?.inputs) as
      { properties?: Record<string, Record<string, unknown>> } | undefined,
)

/** A field per input when they are all plain values; otherwise the inputs are edited as JSON. */
const fields = computed((): Field[] | undefined => {
  const entries = Object.entries(schema.value?.properties ?? {})
  const result = entries.flatMap(([name, value]): Field[] => {
    const type = [value.type].flat().find((candidate) => candidate !== 'null')
    const description =
      typeof value.description === 'string' ? value.description : undefined
    switch (type) {
      case 'string':
        return [
          {
            name,
            type: value.format === 'password' ? 'password' : 'text',
            description,
          },
        ]
      case 'integer':
      case 'number':
        return [{ name, type: 'number', description }]
      case 'boolean':
        return [{ name, type: 'checkbox', description }]
      default:
        return []
    }
  })
  return result.length === entries.length ? result : undefined
})

const values = ref<Record<string, unknown>>({})
const json = ref('{}')
const inputError = ref<string>()

/** A random UUID, also where the page isn't served securely and `crypto.randomUUID` is missing. */
const newUuid = () =>
  '10000000-1000-4000-8000-100000000000'.replace(/[018]/g, (digit) =>
    (
      Number(digit) ^
      (crypto.getRandomValues(new Uint8Array(1))[0]! &
        (15 >> (Number(digit) / 4)))
    ).toString(16),
  )

/** The UUIDs filled in here rather than typed, by input. */
let generated: Record<string, string> = {}
let generatedUsed = false

/**
 * A new UUID for every input that is one and says nothing about its value. It tends to tell a run's messages from
 * another's, which one and the same example would not.
 */
const generate = () => {
  generated = Object.fromEntries(
    Object.entries(schema.value?.properties ?? {})
      .filter(
        ([, value]) =>
          value.format === 'uuid' &&
          !['default', 'example', 'examples', 'const', 'enum'].some(
            (keyword) => value[keyword] !== undefined,
          ),
      )
      .map(([name]) => [name, newUuid()]),
  )
  generatedUsed = false
  return generated
}

const reset = () => {
  const example = {
    ...(exampleWithCheck(schema.value, arazzo.value)?.value as
      Record<string, unknown> | undefined),
    ...generate(),
  }
  values.value = JSON.parse(JSON.stringify(example)) as Record<string, unknown>
  json.value = JSON.stringify(example, null, 2)
  inputError.value = undefined
}
watch(schema, reset, { immediate: true })

const setValue = (field: Field, value: unknown) => {
  values.value = {
    ...values.value,
    [field.name]:
      field.type === 'number' && value !== '' ? Number(value) : value,
  }
}

const steps = reactive<StepRun[]>([])
const result = shallowRef<RunResult>()
const running = ref(false)
let abort: AbortController | undefined

/** Ticks while a run goes, for the elapsed times. */
const now = ref(Date.now())
let ticker: ReturnType<typeof setInterval> | undefined

const finished = computed(
  () =>
    steps.filter((step) => ['succeeded', 'failed'].includes(step.status))
      .length,
)
const current = computed(() =>
  // The innermost one: a step that invokes a workflow runs for as long as that workflow does.
  steps
    .filter((step) => step.status === 'running' || step.status === 'waiting')
    .pop(),
)

const summary = computed(() => {
  if (running.value) {
    // Between two steps none is running: the one up next stands for it, so the text doesn't flicker.
    const step =
      current.value ?? steps.find((candidate) => candidate.status === 'pending')
    return step
      ? `Step ${Math.min(finished.value + 1, steps.length)} of ${steps.length} · ${step.stepId}`
      : steps.length
        ? 'Finishing…'
        : 'Starting…'
  }
  switch (result.value?.status) {
    case 'succeeded':
      return 'Completed'
    case 'stopped':
      return 'Stopped'
    case 'failed':
      return 'Failed'
    default:
      return ''
  }
})

/** The outputs that got a value: a run that failed early has none to show. */
const outputs = computed(() =>
  Object.fromEntries(
    Object.entries(result.value?.outputs ?? {}).filter(
      ([, value]) => value !== undefined,
    ),
  ),
)

const progress = computed(() =>
  steps.length ? Math.round((finished.value / steps.length) * 100) : 0,
)

/** Let the view around the button follow along (it colours the steps in the workflow overview). */
watch(
  () => steps.map((step) => `${step.path}:${step.status}`).join('\n'),
  () => {
    const workflowId = props.workflow?.workflowId
    if (workflowId) {
      root.value?.dispatchEvent(
        runProgressEvent({
          workflowId,
          steps: Object.fromEntries(
            steps
              .filter((step) => step.depth === 0)
              .map((step) => [step.stepId, step.status]),
          ),
        }),
      )
    }
  },
)

const run = async () => {
  if (running.value || !arazzo.value || !props.workflow) {
    return
  }
  if (generatedUsed) {
    // Those of the last run, unless they were typed over.
    const kept = Object.entries(generated).filter(
      ([name, value]) => values.value[name] !== value,
    )
    const typed = Object.fromEntries(
      kept.map(([name]) => [name, values.value[name]]),
    )
    values.value = { ...values.value, ...generate(), ...typed }
  }
  generatedUsed = true
  let inputs = values.value
  if (!fields.value) {
    try {
      inputs = JSON.parse(json.value) as Record<string, unknown>
      inputError.value = undefined
    } catch (error) {
      inputError.value = `The inputs are not valid JSON: ${(error as Error).message}`
      return
    }
  }
  steps.splice(0)
  result.value = undefined
  running.value = true
  abort = new AbortController()
  ticker = setInterval(() => (now.value = Date.now()), 100)
  const credentials = scalarCredentials(workflowAuth.auth, props.options)
  try {
    result.value = await runWorkflow({
      document: arazzo.value,
      documents: props.documents ?? {},
      workflowId: props.workflow.workflowId,
      inputs: JSON.parse(JSON.stringify(inputs)) as Record<string, unknown>,
      http: httpTransport(credentials),
      channels: brokerTransport(props.brokerPath, credentials),
      steps,
      signal: abort.signal,
    })
  } finally {
    clearInterval(ticker)
    running.value = false
  }
}

const stop = () => abort?.abort(new Error('Stopped'))
// Leaving the document ends the run: nothing would show it any more.
onBeforeUnmount(stop)

/** Password inputs and the Authorization header, wherever they turn up in what is shown. */
const mask = (value: unknown): unknown => {
  const secrets = (fields.value ?? [])
    .filter((field) => field.type === 'password')
    .map((field) => values.value[field.name])
  const visit = (item: unknown, key?: string): unknown => {
    if (typeof item === 'string') {
      if (key?.toLowerCase() === 'authorization') {
        return item.replace(/^(\S+\s+)?.+$/s, '$1••••••')
      }
      // By name as well: a password may be the same text as a user name.
      return secrets.includes(item) && /pass|secret/i.test(key ?? '')
        ? '••••••'
        : item
    }
    if (Array.isArray(item)) {
      return item.map((entry) => visit(entry))
    }
    return item && typeof item === 'object'
      ? Object.fromEntries(
          Object.entries(item).map(([name, entry]) => [
            name,
            visit(entry, name),
          ]),
        )
      : item
  }
  return visit(value)
}

const title = computed(
  () => props.workflow?.summary || props.workflow?.workflowId || '',
)

/** Pages that hide Scalar's own Test Request don't want calls made from them, by this button either. */
const available = computed(
  () => !!props.workflow && !props.options?.hideTestRequestButton,
)
</script>

<template>
  <div
    v-if="available"
    ref="root"
    class="inline-flex">
    <button
      :aria-label="`Run workflow ${title}`"
      class="bar-open inline-flex cursor-pointer items-center gap-1.5 rounded border border-border bg-b-1 px-2.5 py-1 text-xs font-medium text-c-1 hover:bg-b-2"
      type="button"
      @click="modal.show()">
      <svg
        aria-hidden="true"
        class="text-green"
        fill="currentColor"
        height="10"
        viewBox="0 0 10 10"
        width="10">
        <path d="M1.5 0.5v9l8-4.5z" />
      </svg>
      {{ running ? `Running ${finished}/${steps.length}` : 'Run' }}
    </button>
    <!-- Closing it leaves the run going; the button above, and the overview, keep showing how far it is. -->
    <ScalarModal
      :aria-label="`Run ${title}`"
      bodyClass="bar-modal-body"
      class="bielu-arazzo-runner-modal"
      maxWidth="1080px"
      size="xl"
      :state="modal">
      <div
        class="bar-panel flex h-full flex-col text-c-1"
        :data-run-status="running ? 'running' : (result?.status ?? 'idle')">
        <header
          class="flex items-center gap-3 border-b border-b-border px-4 py-3">
          <div class="min-w-0 flex-1">
            <div class="text-base font-bold">{{ title }}</div>
            <code class="font-code text-xs text-c-3">{{
              workflow?.workflowId
            }}</code>
          </div>
          <span
            aria-live="polite"
            class="bar-summary text-sm text-c-2"
            >{{ summary }}</span
          >
          <ScalarButton
            v-if="running"
            class="bar-stop"
            size="sm"
            variant="outlined"
            @click="stop"
            >Stop</ScalarButton
          >
          <ScalarButton
            v-else
            class="bar-run"
            size="sm"
            @click="run"
            >{{ result ? 'Run again' : 'Run' }}</ScalarButton
          >
          <button
            aria-label="Close"
            class="cursor-pointer border-0 bg-transparent p-1 text-c-2 hover:text-c-1"
            type="button"
            @click="modal.hide()">
            ✕
          </button>
        </header>
        <div
          aria-label="Run progress"
          :aria-valuenow="progress"
          class="h-1 bg-b-3"
          role="progressbar">
          <div
            class="bar-progress h-full transition-[width] duration-300"
            :class="
              result?.status === 'failed' || result?.status === 'stopped'
                ? 'bg-red'
                : 'bg-green'
            "
            :style="{ width: `${progress}%` }" />
        </div>
        <div class="flex min-h-0 flex-1 flex-col md:flex-row">
          <form
            class="bar-inputs flex shrink-0 flex-col gap-3 overflow-auto border-b border-b-border p-4 md:w-72 md:border-r md:border-b-0 md:border-r-border"
            @submit.prevent="run">
            <div class="flex items-center justify-between">
              <span class="bielu-caption">Inputs</span>
              <button
                v-if="schema"
                class="cursor-pointer border-0 bg-transparent p-0 text-xs text-c-3 hover:text-c-1"
                type="button"
                @click="reset">
                Reset
              </button>
            </div>
            <p
              v-if="fields && !fields.length"
              class="m-0 text-xs text-c-3">
              This workflow takes no inputs.
            </p>
            <template v-if="fields">
              <label
                v-for="field in fields"
                :key="field.name"
                class="flex flex-col gap-1 text-xs text-c-2"
                :title="field.description">
                {{ field.name }}
                <input
                  v-if="field.type === 'checkbox'"
                  :checked="values[field.name] === true"
                  class="self-start"
                  type="checkbox"
                  @change="
                    setValue(field, ($event.target as HTMLInputElement).checked)
                  " />
                <ScalarTextInput
                  v-else
                  class="px-2 py-1.5 text-sm"
                  :data-input="field.name"
                  :modelValue="String(values[field.name] ?? '')"
                  :type="field.type"
                  @update:modelValue="setValue(field, $event)" />
              </label>
              <!-- Enter in a field runs the workflow. -->
              <button
                class="hidden"
                type="submit" />
            </template>
            <ScalarTextArea
              v-else
              v-model="json"
              aria-label="Inputs"
              class="p-2.5 font-code text-xs"
              rows="12"
              spellcheck="false" />
            <p
              v-if="inputError"
              class="m-0 text-xs text-red"
              role="alert">
              {{ inputError }}
            </p>
            <p class="m-0 mt-auto text-xs text-c-3">
              Runs from this page: it calls the real operations and sends real
              messages.
            </p>
          </form>
          <div class="bar-progress-list min-h-0 min-w-0 flex-1 overflow-auto">
            <p
              v-if="!steps.length && !result"
              class="m-0 p-4 text-sm text-c-3">
              Each step shows up here as it runs.
            </p>
            <ol class="m-0 list-none p-0">
              <RunStep
                v-for="step in steps"
                :key="step.path"
                :mask="mask"
                :now="now"
                :step="step" />
            </ol>
            <div
              v-if="result"
              class="bar-result p-4">
              <p
                v-if="result.error"
                class="m-0 text-sm text-red">
                {{ result.error }}
              </p>
              <template v-if="Object.keys(outputs).length">
                <div class="bielu-caption">Workflow outputs</div>
                <pre class="bielu-result mt-1 border-l-green">{{
                  formatValue(mask(outputs))
                }}</pre>
              </template>
            </div>
          </div>
        </div>
      </div>
    </ScalarModal>
  </div>
</template>

<style src="./runner.css"></style>
