<script setup lang="ts">
import { CollapsibleSection } from '@scalar/api-client/components/layout'
import { ScalarButton } from '@scalar/components/button'
import { ScalarModal, useModal } from '@scalar/components/modal'
import { ScalarTeleportRoot } from '@scalar/components/teleport'
import { ScalarTextArea } from '@scalar/components/text-area'
import {
  computed,
  nextTick,
  onBeforeUnmount,
  reactive,
  ref,
  shallowRef,
  watch,
} from 'vue'

import { exampleWithCheck } from '@bielu/scalar-arazzo/helpers/example-input'
import { formatValue } from '@bielu/scalar-arazzo/helpers/format'
import { normalizeArazzoDocument } from '@bielu/scalar-arazzo/helpers/normalize'
import type {
  ArazzoDocument,
  ArazzoWorkflow,
  PluginEventBus,
  PluginNavigationEntry,
} from '@bielu/scalar-arazzo/types'
import { askedInputs, type Question, inputsSchema, pickInputs } from './ask'
import AuthenticationSections from './AuthenticationSections.vue'
import {
  scalarCredentials,
  type SecuredSource,
  sourcesToAuthorize,
} from './credentials'
import { runWorkflow, type RunResult, type StepRun } from './engine'
import { fieldsOf, inputsOf } from './fields'
import InputTable from './InputTable.vue'
import { runProgressEvent } from '@bielu/scalar-arazzo/helpers/run-progress'
import RunQuestion from './RunQuestion.vue'
import RunStep from './RunStep.vue'
import { maskUrl, maskValue, passwordsIn } from './secrets'
import { signInWithPopup, sourcesToSignIn } from './sign-in'
import { channelTransport, signalrTransport } from './signalr'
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
  askExtension?: string
  ignoreProxy?: boolean
}>()

const root = ref<HTMLElement>()
const modal = useModal()
const arazzo = computed(() => normalizeArazzoDocument(props.document))

/** The inputs the run asks for when it gets to them, so not before it. */
const asked = computed(() => askedInputs(props.workflow, props.askExtension))
const schema = computed(() => {
  const all = inputsSchema(arazzo.value, props.workflow)
  return all && pickInputs(all, (name) => !asked.value.has(name))
})

/** A field per input when they are all plain values; otherwise the inputs are edited as JSON. */
const fields = computed(() => fieldsOf(schema.value))

/** What the fields hold, and the optional ones a run is started without (see `InputTable`). */
const values = ref<Record<string, unknown>>({})
const omitted = ref<Record<string, boolean>>({})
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

/** The inputs of the last run with a new UUID in place of each one filled in here, and what was typed or removed as it is. */
const refreshed = (last: Record<string, unknown>) => {
  const untouched = Object.entries(generated).filter(
    ([name, value]) => last[name] === value,
  )
  const fresh = generate()
  return {
    ...last,
    ...Object.fromEntries(untouched.map(([name]) => [name, fresh[name]])),
  }
}

const reset = () => {
  const example = {
    ...(exampleWithCheck(schema.value, arazzo.value)?.value as
      Record<string, unknown> | undefined),
    ...generate(),
  }
  values.value = JSON.parse(JSON.stringify(example)) as Record<string, unknown>
  json.value = JSON.stringify(example, null, 2)
  omitted.value = {}
  inputError.value = undefined
}
watch(schema, reset, { immediate: true })

/** The proxy the calls go through, which may not be meant for them. */
const callProxy = computed(() =>
  props.ignoreProxy
    ? undefined
    : (props.options?.proxyUrl as string | undefined),
)

/** The sources this workflow calls that ask for credentials. */
const toAuthorize = computed(() =>
  arazzo.value && props.workflow
    ? sourcesToAuthorize(
        arazzo.value,
        props.workflow,
        props.documents ?? {},
        callProxy.value,
      )
    : [],
)

const steps = reactive<StepRun[]>([])
/** What the run waits for the reader to say, and where the answer goes. */
const question = shallowRef<
  Question & {
    values?: Record<string, unknown>
    answer: (inputs: Record<string, unknown>) => void
  }
>()
/**
 * The passwords this run was given, before it or when it asked, not to be shown. Not read from the form, which
 * may have been edited since while the run is still shown.
 */
const secrets = ref<string[]>([])
const hide = (found: string[]) => {
  secrets.value = [...new Set([...secrets.value, ...found])]
}

const ask = (asked: Question) =>
  new Promise<Record<string, unknown>>((resolve, reject) => {
    // The inputs of a workflow can be written as JSON, as before a run.
    if (!asked.suggest && !fieldsOf(asked.schema)) {
      reject(new Error('It asks for an object or a list, which has no form'))
      return
    }
    question.value = {
      ...asked,
      message: asked.message && String(mask(asked.message)),
      // A default is what the workflow gets when nobody says otherwise, whatever the example.
      values: asked.suggest && {
        ...(exampleWithCheck(asked.schema, asked.document)?.value as
          Record<string, unknown> | undefined),
        ...asked.suggest,
      },
      answer: (inputs) => {
        question.value = undefined
        hide(passwordsIn(asked.document, asked.schema, inputs))
        resolve(inputs)
      },
    }
  })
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
  if (question.value) {
    return 'Waiting for your answer'
  }
  if (signIn.value) {
    return 'Sign in to run'
  }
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
  // A branch not taken leaves its steps skipped, and the run no less complete.
  result.value?.status === 'succeeded'
    ? 100
    : steps.length
      ? Math.round((finished.value / steps.length) * 100)
      : 0,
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
  let inputs: Record<string, unknown>
  if (fields.value) {
    if (generatedUsed) {
      values.value = refreshed(values.value)
    }
    inputs = inputsOf(fields.value, values.value, omitted.value)
  } else {
    try {
      inputs = JSON.parse(json.value) as Record<string, unknown>
      inputError.value = undefined
    } catch (error) {
      inputError.value = `The inputs are not valid JSON: ${(error as Error).message}`
      return
    }
    // Written back only when there is a new one, which leaves the text as it was typed otherwise.
    if (
      generatedUsed &&
      Object.entries(generated).some(
        ([name, value]) => inputs?.[name] === value,
      )
    ) {
      inputs = refreshed(inputs)
      json.value = JSON.stringify(inputs, null, 2)
    }
  }
  generatedUsed = true
  steps.splice(0)
  secrets.value = passwordsIn(arazzo.value, schema.value, inputs)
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
      http: httpTransport(credentials, callProxy.value, hide),
      channels: channelTransport(
        brokerTransport(props.brokerPath, credentials),
        signalrTransport(credentials),
      ),
      steps,
      signal: abort.signal,
      ask,
      // Also those nobody typed: a default, or what a step passes on.
      started: (document, workflow, given) =>
        hide(passwordsIn(document, inputsSchema(document, workflow), given)),
      askExtension: props.askExtension,
    })
  } finally {
    question.value = undefined
    clearInterval(ticker)
    running.value = false
  }
}

/** What a run waits for before it starts: the sources to sign in to, and what went wrong at the last try. */
const signIn = shallowRef<{
  sources: SecuredSource[]
  busy?: boolean
  message?: string
}>()
const signInForm = ref<HTMLElement>()
/** Told not to sign in, which a workflow may be about, so it isn't asked for every run. */
let anonymous = false
/** Tells the current try from one that was given up, whose popup may still be answered. */
let attempt = 0

const cancelSignIn = () => {
  attempt++
  signIn.value = undefined
}

/**
 * Runs the workflow, once the reader is signed in to what it calls: at the provider for single sign-on, in Scalar's
 * own Authentication section for anything typed in, as a user name and password.
 */
const start = async () => {
  if (running.value || signIn.value?.busy) {
    return
  }
  const missing = () =>
    sourcesToSignIn(
      toAuthorize.value,
      workflowAuth.auth,
      props.options,
      props.ignoreProxy,
    )
  const sources = anonymous ? [] : missing()
  if (sources.length) {
    const asked = !!signIn.value
    const current = ++attempt
    signIn.value = { sources, busy: true }
    let message: string | undefined
    try {
      message = await signInWithPopup(
        sources,
        workflowAuth,
        props.options,
        () => current === attempt,
      )
    } catch (error) {
      message = (error as Error).message
    }
    if (current !== attempt) {
      return
    }
    const left = missing()
    if (left.length) {
      signIn.value = {
        sources: left,
        message:
          message ||
          (asked
            ? `Nothing valid was entered for ${left.map(({ name }) => name).join(', ')}.`
            : undefined),
      }
      await nextTick()
      const inForm = (selector: string) =>
        signInForm.value?.querySelector<HTMLElement>(selector)
      ;(
        inForm('[contenteditable="true"], input') ??
        inForm('button:not([disabled])')
      )?.focus()
      return
    }
  }
  signIn.value = undefined
  await run()
}

const runAnonymously = () => {
  anonymous = true
  cancelSignIn()
  void run()
}

const stop = () => abort?.abort(new Error('Stopped'))
// Leaving the document ends the run: nothing would show it any more.
onBeforeUnmount(() => {
  cancelSignIn()
  stop()
})

/** The run's passwords and cookies, and the Authorization header, wherever they turn up in what is shown. */
const mask = (value: unknown) => maskValue(value, secrets.value)

/** The same for the URL of a request, where `names` are the parameters that hold credentials. */
const maskSentUrl = (url: string, names: string[]) =>
  maskUrl(url, secrets.value, names)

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
      {{
        question
          ? 'Answer needed'
          : running
            ? `Running ${finished}/${steps.length}`
            : 'Run'
      }}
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
        class="bar-panel relative flex h-full flex-col text-c-1"
        :data-run-status="running ? 'running' : (result?.status ?? 'idle')">
        <header
          class="flex items-center gap-3 border-b border-b-border px-4 py-3"
          :inert="!!signIn">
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
            :disabled="!!signIn"
            size="sm"
            @click="start"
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
        <!-- On a narrow screen the two sides are below each other and scroll as one. Lists open in here: at the end of the page, where they go otherwise, they are behind the dialog. -->
        <ScalarTeleportRoot id="bielu-arazzo-runner-popups">
          <div
            class="bar-columns scalar-app scalar-client flex min-h-0 flex-1 flex-col overflow-y-auto leading-normal md:flex-row md:overflow-hidden"
            :inert="!!signIn">
            <!-- Laid out as Scalar's Test Request: what goes in on the left, what comes out on the right. -->
            <div
              class="bar-request custom-scroll min-w-0 shrink-0 border-b md:w-1/2 md:overflow-y-auto md:border-r md:border-b-0">
              <AuthenticationSections
                :options="options"
                sectionClass="bar-authentication"
                :sources="toAuthorize" />
              <CollapsibleSection
                class="bar-inputs"
                :itemCount="fields?.length">
                <template #title>Inputs</template>
                <template
                  v-if="schema && (!fields || fields.length)"
                  #actions>
                  <ScalarButton
                    class="bar-reset h-fit px-1 py-0.5"
                    size="sm"
                    variant="ghost"
                    @click="reset">
                    Reset
                  </ScalarButton>
                </template>
                <p
                  v-if="fields && !fields.length"
                  class="m-0 border-t px-3 py-2 text-sm text-c-3">
                  This workflow takes no inputs{{
                    asked.size ? ' to start with' : ''
                  }}.
                </p>
                <!-- Enter in a field runs the workflow. -->
                <InputTable
                  v-else-if="fields"
                  v-model:omitted="omitted"
                  v-model:values="values"
                  :fields="fields"
                  @submit="start" />
                <ScalarTextArea
                  v-else
                  v-model="json"
                  aria-label="Inputs"
                  class="rounded-none border-t p-3 font-code text-xs shadow-none"
                  rows="12"
                  spellcheck="false" />
              </CollapsibleSection>
              <p
                v-if="inputError"
                class="bar-input-error m-0 px-3 pt-2 text-sm text-red"
                role="alert">
                {{ inputError }}
              </p>
              <p
                v-if="asked.size"
                class="bar-asked m-0 px-3 pt-2 text-xs text-c-3">
                Asked during the run: {{ [...asked].join(', ') }}.
              </p>
              <p class="m-0 px-3 py-2 text-xs text-c-3">
                Runs from this page: it calls the real operations and sends real
                messages.
              </p>
            </div>
            <div
              class="bar-progress-list custom-scroll min-w-0 shrink-0 md:min-h-0 md:flex-1 md:overflow-y-auto">
              <CollapsibleSection :itemCount="steps.length">
                <template #title>Steps</template>
                <p
                  v-if="!steps.length"
                  class="m-0 border-t px-3 py-2 text-sm text-c-3">
                  Each step shows up here as it runs.
                </p>
                <ol
                  v-else
                  class="m-0 list-none border-t p-0">
                  <RunStep
                    v-for="step in steps"
                    :key="step.path"
                    :mask="mask"
                    :mask-url="maskSentUrl"
                    :now="now"
                    :step="step">
                    <RunQuestion
                      v-if="question?.path === step.path"
                      :question="question"
                      @answer="question.answer($event)" />
                  </RunStep>
                </ol>
              </CollapsibleSection>
              <p
                v-if="result?.error"
                class="bar-result m-0 px-3 py-2 text-sm text-red">
                {{ mask(result.error) }}
              </p>
              <CollapsibleSection
                v-if="result && Object.keys(outputs).length"
                class="bar-result">
                <template #title>Workflow outputs</template>
                <pre
                  class="m-0 border-t px-3 py-2 font-code text-xs wrap-anywhere whitespace-pre-wrap"
                  >{{ formatValue(mask(outputs)) }}</pre>
              </CollapsibleSection>
            </div>
          </div>
          <!-- Over the dialog, and in here for the lists of its sections to open above it. -->
          <div
            v-if="signIn"
            class="bar-sign-in-backdrop absolute inset-0 z-10 flex items-start justify-center overflow-y-auto p-4 pt-16"
            @keydown.esc.stop.prevent="cancelSignIn">
            <form
              ref="signInForm"
              aria-label="Sign in to run"
              class="bar-sign-in scalar-app scalar-client w-full max-w-xl rounded-lg border bg-b-1 leading-normal shadow-lg"
              role="dialog"
              @submit.prevent="start">
              <div class="px-4 py-3">
                <div class="text-base font-bold">Sign in to run</div>
                <p
                  aria-live="polite"
                  class="m-0 text-sm text-c-2">
                  {{
                    signIn.busy
                      ? 'Finish signing in in the window that opened.'
                      : `This workflow calls ${signIn.sources.map(({ name }) => name).join(', ')}, which you are not signed in to.`
                  }}
                </p>
                <p
                  v-if="signIn.message"
                  class="bar-sign-in-error m-0 pt-1 text-sm text-red"
                  role="alert">
                  {{ signIn.message }}
                </p>
              </div>
              <AuthenticationSections
                v-if="!signIn.busy"
                isStatic
                :options="options"
                sectionClass="bar-sign-in-source border-t"
                :sources="signIn.sources" />
              <div class="flex items-center gap-2 border-t px-4 py-3">
                <ScalarButton
                  class="bar-sign-in-skip"
                  size="sm"
                  type="button"
                  variant="ghost"
                  @click="runAnonymously"
                  >Run without signing in</ScalarButton
                >
                <span class="flex-1" />
                <ScalarButton
                  class="bar-sign-in-cancel"
                  size="sm"
                  type="button"
                  variant="outlined"
                  @click="cancelSignIn"
                  >Cancel</ScalarButton
                >
                <ScalarButton
                  v-if="!signIn.busy"
                  class="bar-sign-in-run"
                  size="sm"
                  type="submit"
                  >Sign in and run</ScalarButton
                >
              </div>
            </form>
          </div>
        </ScalarTeleportRoot>
      </div>
    </ScalarModal>
  </div>
</template>

<style src="./runner.css"></style>
