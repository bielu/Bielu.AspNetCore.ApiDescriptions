<script setup lang="ts">
import {
  HttpTransportType,
  type HubConnection,
  type IHttpConnectionOptions,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr'
import { operationKey } from '@bielu/scalar-core'
import { ScalarButton } from '@scalar/components/button'
import { ScalarModal, useModal } from '@scalar/components/modal'
import { ScalarTextInput } from '@scalar/components/text-input'
import { cva } from '@scalar/use-hooks/useBindCx'
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { getAuthState, resolveSignalRAuth } from '../auth'
import { resolveDocuments } from '../discovery'
import { callableOperations, openRequest } from '../requests'
import { loadSignalRHubs } from '../signalr-bindings'
import SignalRLog from './SignalRLog.vue'
import SignalRMethod from './SignalRMethod.vue'
import type {
  LogEntry,
  SignalRDocumentRef,
  SignalRHubModel,
  SignalROperationModel,
} from '../types'

// `options` is the Scalar configuration Scalar binds to the element; `documents` is an optional
// explicit override. Documents are otherwise auto-discovered from `options.sources`.
const props = defineProps<{
  options?: Record<string, any>
  documents?: SignalRDocumentRef[]
}>()

type TransportChoice =
  'auto' | 'webSockets' | 'serverSentEvents' | 'longPolling'

const loading = ref(true)
const hubs = ref<SignalRHubModel[]>([])
// The console's own root element, used to discover which Scalar document it is rendered under.
const rootEl = ref<HTMLElement | null>(null)
// Scalar's active document slug (null on stock Scalar / standalone use, where the picker is shown).
const activeDocumentSlug = ref<string | null>(null)
const selectedDocumentName = ref<string | null>(null)
const selectedKey = ref<string | null>(null)
const baseUrlOverride = ref('')
const transport = ref<TransportChoice>('auto')
const state = ref<HubConnectionState>(HubConnectionState.Disconnected)
const log = reactive<LogEntry[]>([])
// Per-operation state survives hub switches, so it is keyed by hub + operation id (operations from
// different hubs/documents can share an `op.id`, which would otherwise overwrite each other).
const invokeArgs = reactive<Record<string, string>>({})
const results = reactive<Record<string, { ok: boolean; text: string }>>({})
// Which method is selected per hub (keyed by hubKey), and which message of an op is the active example.
const selectedMethodIds = reactive<Record<string, string>>({})
const selectedMessageIndex = reactive<Record<string, number>>({})

// The calls waiting for their answer.
const busy = reactive<Record<string, boolean>>({})
// The dialog an operation's own Test Request button opens. It is this console for one method: same connection, same log.
const requestDialog = useModal()

let connection: HubConnection | null = null

const hubKey = (hub: SignalRHubModel) =>
  `${hub.documentName}:${hub.channelName}`
// A hub-scoped key for an operation. All displayed operations belong to the selected hub, so the
// selected hub key uniquely scopes them.
const opKey = (op: SignalROperationModel) => `${selectedKey.value}:${op.id}`

const uniqueDocuments = computed(() => {
  const seen = new Set<string>()
  const docs: string[] = []
  for (const h of hubs.value) {
    if (!seen.has(h.documentName)) {
      seen.add(h.documentName)
      docs.push(h.documentName)
    }
  }
  return docs
})

// Scope the visible hubs to Scalar's active document when known (so the console reflects the
// document the user is viewing), otherwise to the manually picked document. Falls back to all hubs
// only when neither is set.
const scopedDocumentName = computed(
  () => activeDocumentSlug.value ?? selectedDocumentName.value,
)
const filteredHubs = computed(() =>
  scopedDocumentName.value
    ? hubs.value.filter((h) => h.documentName === scopedDocumentName.value)
    : hubs.value,
)

// The document picker only makes sense when the console spans several documents itself. Once it is
// scoped to Scalar's active document, the active document is authoritative, so the picker is hidden.
const showDocumentPicker = computed(
  () => !activeDocumentSlug.value && uniqueDocuments.value.length > 1,
)

const selectedHub = computed(
  () =>
    filteredHubs.value.find((hub) => hubKey(hub) === selectedKey.value) ?? null,
)
const clientToServer = computed(
  () =>
    selectedHub.value?.operations.filter(
      (op) => op.direction === 'clientToServer',
    ) ?? [],
)
const serverToClient = computed(
  () =>
    selectedHub.value?.operations.filter(
      (op) => op.direction === 'serverToClient',
    ) ?? [],
)
// The selected method id for the current hub, persisted per hub so switching hubs keeps each choice.
const selectedMethodId = computed<string | null>({
  get: () =>
    selectedKey.value ? (selectedMethodIds[selectedKey.value] ?? null) : null,
  set: (value) => {
    if (selectedKey.value && value) {
      selectedMethodIds[selectedKey.value] = value
    }
  },
})
const selectedMethod = computed(
  () =>
    clientToServer.value.find((op) => op.id === selectedMethodId.value) ?? null,
)
const isConnected = computed(() => state.value === HubConnectionState.Connected)
// Variants as cva recipes, like Scalar's components. Class names are written out in full, so Tailwind
// finds them when it scans this file for the utilities to generate.
const statePill = cva({
  base: 'bielu-pill',
  variants: {
    connected: { true: 'bg-green/18 text-green', false: 'bg-b-2 text-c-2' },
  },
})

const stateLabel = computed(
  () => HubConnectionState[state.value] ?? 'Disconnected',
)

const hubUrl = computed(() => {
  const hub = selectedHub.value
  if (!hub) {
    return ''
  }
  const base = (baseUrlOverride.value || hub.baseUrl || '').replace(/\/+$/, '')
  const path = hub.hubPath.startsWith('/') ? hub.hubPath : `/${hub.hubPath}`
  return `${base}${path}`
})

function addLog(dir: LogEntry['dir'], text: string) {
  log.unshift({ time: new Date().toLocaleTimeString(), dir, text })
  if (log.length > 200) {
    log.pop()
  }
}

function transportFlag(): HttpTransportType | undefined {
  switch (transport.value) {
    case 'webSockets':
      return HttpTransportType.WebSockets
    case 'serverSentEvents':
      return HttpTransportType.ServerSentEvents
    case 'longPolling':
      return HttpTransportType.LongPolling
    default:
      return undefined
  }
}

/**
 * Parse the editor contents into a positional argument array. Throws on invalid JSON so malformed
 * input surfaces as a validation error instead of being silently sent as a raw string argument.
 */
function parseArgs(raw: string): unknown[] {
  const text = (raw ?? '').trim()
  if (!text) {
    return []
  }
  const parsed = JSON.parse(text)
  return Array.isArray(parsed) ? parsed : [parsed]
}

async function disconnect() {
  if (connection) {
    try {
      await connection.stop()
    } catch {
      // ignore stop errors
    }
    connection = null
  }
  state.value = HubConnectionState.Disconnected
}

/** Connects to the selected hub; resolves to what went wrong, if anything. */
async function connect(): Promise<string | undefined> {
  const hub = selectedHub.value
  if (!hub) {
    return 'No hub selected.'
  }
  await disconnect()

  // Resolve Scalar's current auth state → no-op on stock Scalar or when no scheme is selected.
  const authState = getAuthState()
  const authResult = resolveSignalRAuth(
    hub.documentName,
    hub.securitySchemes,
    authState,
  )
  for (const warn of authResult.warnings) {
    addLog('sys', `Auth warning: ${warn}`)
  }

  // Warn when the hub declares security schemes but no credentials were resolved.
  const hasSchemes =
    hub.securitySchemes && Object.keys(hub.securitySchemes).length > 0
  const resolvedCredentials =
    Object.keys(authResult.queryParams).length > 0 || !!authResult.accessToken
  if (hasSchemes && !resolvedCredentials) {
    if (!authState) {
      addLog(
        'sys',
        'Auth: no Scalar auth state available — this Scalar version may predate the plugin auth-state API (Scalar ≥ 2.16.12).',
      )
    } else {
      addLog(
        'sys',
        `Auth: no credentials resolved for document "${hub.documentName}" — select a security scheme in the Authentication panel and enter your credentials.`,
      )
    }
  }

  // Append any resolved query params (e.g. api_key) to the hub URL.
  let effectiveUrl = hubUrl.value
  if (Object.keys(authResult.queryParams).length > 0) {
    const qs = new URLSearchParams(authResult.queryParams).toString()
    effectiveUrl += (effectiveUrl.includes('?') ? '&' : '?') + qs
  }

  const flag = transportFlag()
  const withUrlOptions: IHttpConnectionOptions =
    flag !== undefined ? { transport: flag } : {}
  if (authResult.accessToken) {
    const token = authResult.accessToken
    withUrlOptions.accessTokenFactory = () => token
  }

  connection = new HubConnectionBuilder()
    .withUrl(effectiveUrl, withUrlOptions)
    .configureLogging(LogLevel.Warning)
    .withAutomaticReconnect()
    .build()

  for (const op of serverToClient.value) {
    connection.on(op.target, (...args: unknown[]) => {
      addLog(
        'in',
        `${op.target}(${args.map((arg) => JSON.stringify(arg)).join(', ')})`,
      )
    })
  }

  connection.onclose((error) => {
    state.value = HubConnectionState.Disconnected
    addLog('sys', error ? `Disconnected: ${error.message}` : 'Disconnected')
  })
  connection.onreconnecting(() => {
    state.value = HubConnectionState.Reconnecting
    addLog('sys', 'Reconnecting…')
  })
  connection.onreconnected(() => {
    state.value = HubConnectionState.Connected
    addLog('sys', 'Reconnected')
  })

  try {
    addLog('sys', `Connecting to ${effectiveUrl}…`)
    await connection.start()
    state.value = HubConnectionState.Connected
    addLog('sys', 'Connected')
  } catch (error: any) {
    state.value = HubConnectionState.Disconnected
    const problem = `Connection failed: ${error?.message ?? error}`
    addLog('sys', problem)
    return problem
  }
  return undefined
}

/** Drain a SignalR stream into an array, logging each item as it arrives. */
function streamAll(target: string, args: unknown[]): Promise<unknown[]> {
  return new Promise((resolve, reject) => {
    const items: unknown[] = []
    connection!.stream(target, ...args).subscribe({
      next: (item: unknown) => {
        items.push(item)
        addLog('in', `← ${JSON.stringify(item)}`)
      },
      error: (error: unknown) => reject(error),
      complete: () => resolve(items),
    })
  })
}

async function testRequest(op: SignalROperationModel) {
  const key = opKey(op)
  // ScalarButton's `disabled` only sets aria-disabled, so a click still lands here.
  if (busy[key]) {
    return
  }
  busy[key] = true
  try {
    await call(op, key)
  } finally {
    busy[key] = false
  }
}

async function call(op: SignalROperationModel, key: string) {
  delete results[key]
  let args: unknown[]
  try {
    args = parseArgs(invokeArgs[key])
  } catch (error: any) {
    results[key] = {
      ok: false,
      text: `Invalid JSON arguments: ${error?.message ?? error}`,
    }
    return
  }
  const problem = isConnected.value ? undefined : await connect()
  if (problem || !connection) {
    results[key] = { ok: false, text: problem ?? 'Not connected.' }
    return
  }
  addLog(
    'out',
    `${op.target}(${args.map((arg) => JSON.stringify(arg)).join(', ')})`,
  )
  try {
    if (op.callType === 'send') {
      await connection.send(op.target, ...args)
      results[key] = { ok: true, text: 'Sent (fire-and-forget, no response).' }
    } else if (op.callType === 'streamInvocation') {
      const items = await streamAll(op.target, args)
      results[key] = {
        ok: true,
        text: `Stream completed: ${items.length} item(s).\n${JSON.stringify(items, null, 2)}`,
      }
    } else {
      const result = await connection.invoke(op.target, ...args)
      const text =
        result === undefined
          ? 'Completed (no return value).'
          : JSON.stringify(result, null, 2)
      results[key] = { ok: true, text }
      if (result !== undefined) {
        addLog('in', `← ${JSON.stringify(result)}`)
      }
    }
  } catch (error: any) {
    results[key] = { ok: false, text: `Error: ${error?.message ?? error}` }
    addLog('sys', `Invoke failed: ${error?.message ?? error}`)
  }
}

function methodLabel(op: SignalROperationModel): string {
  return (op.callType ?? 'invoke').toUpperCase()
}

/** The example string for a given message of an operation (falls back to an empty array). */
function exampleFor(op: SignalROperationModel | null, index: number): string {
  return op?.messages?.[index]?.example ?? '[]'
}

/** Select a message and (re)fill the arguments editor with its generated example. */
function applyExample(op: SignalROperationModel, index: number) {
  const key = opKey(op)
  selectedMessageIndex[key] = index
  invokeArgs[key] = exampleFor(op, index)
}

/** Prefill an operation's editor with its first example, but only if it is still untouched. */
function ensurePrefilled(op: SignalROperationModel) {
  const key = opKey(op)
  if (invokeArgs[key] === undefined) {
    applyExample(op, selectedMessageIndex[key] ?? 0)
  }
}

// Keep the selected hub within the visible (document-scoped) set. Fires when the document changes
// (picker or active-document detection) and when hubs finish loading.
watch(
  filteredHubs,
  (list) => {
    if (!list.some((hub) => hubKey(hub) === selectedKey.value)) {
      selectedKey.value = list[0] ? hubKey(list[0]) : null
    }
  },
  { immediate: true },
)

watch(selectedHub, (hub) => {
  baseUrlOverride.value = hub?.baseUrl ?? ''
  void disconnect()
})

// Editing the Base URL or Transport changes the endpoint, so drop any live connection — the next
// Connect rebuilds it from the current hubUrl/transport settings.
watch([baseUrlOverride, transport], () => {
  void disconnect()
})

// When the available methods change (e.g. a different hub), select the first one and prefill it.
watch(
  clientToServer,
  (ops) => {
    if (!ops.some((op) => op.id === selectedMethodId.value)) {
      selectedMethodId.value = ops[0]?.id ?? null
    }
    ops.forEach(ensurePrefilled)
  },
  { immediate: true },
)

// Selecting a different method prefills its editor on first visit.
watch(selectedMethod, (op) => {
  if (op) {
    ensurePrefilled(op)
  }
})

/**
 * Discover Scalar's active document from the plugin-view wrapper this console is rendered inside.
 * Scalar renders each `content.end` plugin view under a `<div id="{documentSlug}/plugin-view/…">`
 * scoped to the active document, so the slug is the id prefix. Returns null when the console is not
 * inside such a wrapper (stock Scalar / standalone), leaving the multi-document picker in place.
 */
function detectActiveDocumentSlug(): string | null {
  const wrapper = rootEl.value?.closest('[id*="/plugin-view/"]')
  const slug = wrapper?.id.split('/plugin-view/')[0]
  return slug || null
}

/** Opens the dialog for the operation whose Test Request button was clicked. */
function openRequestFor(key: string) {
  for (const hub of filteredHubs.value) {
    const op = hub.operations.find(({ id }) => requestKey(hub, id) === key)
    if (op) {
      selectedKey.value = hubKey(hub)
      selectedMethodIds[hubKey(hub)] = op.id
      requestDialog.show()
      return
    }
  }
}

const requestKey = (hub: SignalRHubModel, operationId: string) =>
  operationKey(activeDocumentSlug.value ?? hub.documentName, operationId)

/** Gives the operations of the document this console is in their Test Request button. */
function addRequestButtons() {
  callableOperations.value = new Set(
    filteredHubs.value.flatMap((hub) =>
      hub.operations
        .filter((op) => op.direction === 'clientToServer')
        .map((op) => requestKey(hub, op.id)),
    ),
  )
  openRequest.value = openRequestFor
}

function removeRequestButtons() {
  // Scalar mounts the next document's console before it removes this one.
  if (openRequest.value === openRequestFor) {
    openRequest.value = null
    callableOperations.value = new Set()
  }
}

async function init() {
  loading.value = true
  hubs.value = await loadSignalRHubs(
    resolveDocuments(props.options, props.documents),
  )
  // Seed a default document for the picker; the active-document scope (when detected) overrides it.
  if (hubs.value.length > 0 && !selectedDocumentName.value) {
    selectedDocumentName.value = hubs.value[0].documentName
  }
  loading.value = false
  if (activeDocumentSlug.value && rootEl.value) {
    addRequestButtons()
  }
}

void init()
onMounted(() => {
  activeDocumentSlug.value = detectActiveDocumentSlug()
})
onBeforeUnmount(() => {
  removeRequestButtons()
  void disconnect()
})
</script>

<template>
  <section
    ref="rootEl"
    class="bsr mt-8 max-w-(--bsr-content-max-width,none) border-t border-border px-(--bsr-content-padding,var(--scalar-content-padding,24px)) pt-10 pb-12 font-sans text-base text-c-1">
    <header class="mb-5 flex items-center gap-3">
      <h2 class="m-0 text-xl">SignalR</h2>
      <span :class="statePill({ connected: isConnected })">{{
        stateLabel
      }}</span>
    </header>

    <p
      v-if="loading"
      class="text-c-3">
      Loading SignalR hubs…
    </p>
    <p
      v-else-if="filteredHubs.length === 0"
      class="text-c-3">
      No SignalR hubs found in
      {{ activeDocumentSlug ? 'this document' : 'the AsyncAPI document(s)' }}.
    </p>

    <template v-else>
      <!-- Connection bar -->
      <div class="mb-3.5 bielu-card">
        <div class="flex flex-wrap items-end gap-3">
          <label
            v-if="showDocumentPicker"
            class="flex flex-col gap-1">
            <span class="bielu-caption">Document</span>
            <select
              class="bielu-select"
              v-model="selectedDocumentName">
              <option
                v-for="doc in uniqueDocuments"
                :key="doc"
                :value="doc">
                {{ doc }}
              </option>
            </select>
          </label>
          <label class="flex flex-col gap-1">
            <span class="bielu-caption">Hub</span>
            <select
              class="bielu-select"
              v-model="selectedKey">
              <option
                v-for="hub in filteredHubs"
                :key="hubKey(hub)"
                :value="hubKey(hub)">
                {{ hub.channelName }} ({{ hub.hubPath }})
              </option>
            </select>
          </label>
          <label class="flex min-w-48 flex-1 flex-col gap-1">
            <span class="bielu-caption">Base URL</span>
            <ScalarTextInput
              v-model="baseUrlOverride"
              class="px-2 py-1.5"
              spellcheck="false" />
          </label>
          <label class="flex flex-col gap-1">
            <span class="bielu-caption">Transport</span>
            <select
              class="bielu-select"
              v-model="transport">
              <option value="auto">Auto</option>
              <option value="webSockets">WebSockets</option>
              <option value="serverSentEvents">Server-Sent Events</option>
              <option value="longPolling">Long Polling</option>
            </select>
          </label>
        </div>
        <div class="mt-3 flex flex-wrap items-center gap-3">
          <code
            class="min-w-40 flex-1 font-code text-sm wrap-anywhere text-c-2"
            >{{ hubUrl }}</code
          >
          <ScalarButton
            v-if="!isConnected"
            size="sm"
            @click="connect"
            >Connect</ScalarButton
          >
          <ScalarButton
            v-else
            size="sm"
            variant="outlined"
            @click="disconnect"
            >Disconnect</ScalarButton
          >
        </div>
      </div>

      <!-- Two columns on wide screens (interactive methods | events + log); stacked on narrow. -->
      <div class="grid grid-cols-1 items-start gap-x-8 min-[60rem]:grid-cols-2">
        <!-- Left column: client -> server methods. Pick one, edit the prefilled example, send. -->
        <div class="min-w-0">
          <h3 class="mt-5 mb-2 text-base font-medium">Methods</h3>
          <p
            v-if="clientToServer.length === 0"
            class="text-c-3">
            No invocable hub methods.
          </p>
          <article
            v-else
            class="mb-3.5 bielu-card">
            <div class="flex flex-wrap items-end gap-3">
              <label class="flex min-w-48 flex-1 flex-col gap-1">
                <span class="bielu-caption">Method</span>
                <select
                  class="bielu-select"
                  v-model="selectedMethodId">
                  <option
                    v-for="op in clientToServer"
                    :key="op.id"
                    :value="op.id">
                    {{ op.target }} · {{ methodLabel(op) }}
                  </option>
                </select>
              </label>
              <label
                v-if="selectedMethod && selectedMethod.messages.length > 1"
                class="flex min-w-48 flex-1 flex-col gap-1">
                <span class="bielu-caption">Message</span>
                <select
                  class="bielu-select"
                  :value="selectedMessageIndex[opKey(selectedMethod)] ?? 0"
                  @change="
                    applyExample(
                      selectedMethod,
                      Number(($event.target as HTMLSelectElement).value),
                    )
                  ">
                  <option
                    v-for="(message, index) in selectedMethod.messages"
                    :key="message.name"
                    :value="index">
                    {{ message.title || message.name }}
                  </option>
                </select>
              </label>
            </div>

            <SignalRMethod
              v-if="selectedMethod"
              v-model:args="invokeArgs[opKey(selectedMethod)]"
              class="mt-3.5"
              :busy="!!busy[opKey(selectedMethod)]"
              :hubUrl="hubUrl"
              :method="selectedMethod"
              :result="results[opKey(selectedMethod)]"
              @reset="
                applyExample(
                  selectedMethod,
                  selectedMessageIndex[opKey(selectedMethod)] ?? 0,
                )
              "
              @send="testRequest(selectedMethod)" />
          </article>
        </div>

        <!-- Right column: the live message log (the useful part) above the events reference. -->
        <div class="min-w-0">
          <!-- Live message log -->
          <h3 class="mt-5 mb-2 text-base font-medium">Messages</h3>
          <SignalRLog :entries="log" />

          <!-- Server -> client events reference -->
          <h3 class="mt-5 mb-2 text-base font-medium">Events</h3>
          <p
            v-if="serverToClient.length === 0"
            class="text-c-3">
            No server-to-client events.
          </p>
          <article
            v-for="op in serverToClient"
            :key="op.id"
            class="mb-3.5 bielu-card">
            <div class="flex items-center gap-2.5">
              <span class="bielu-tag bg-green/16 text-green">EVENT</span>
              <span class="font-code font-medium">{{ op.target }}</span>
              <span class="text-xxs text-c-3">server → client</span>
            </div>
            <p
              v-if="op.summary"
              class="mt-1.5 mb-0 text-c-3">
              {{ op.summary }}
            </p>
            <pre
              v-if="op.messages.length > 0"
              class="bielu-result mt-2.5 border-l-c-3"
              >{{ op.messages[0].example }}</pre>
          </article>
        </div>
      </div>
    </template>

    <ScalarModal
      v-if="selectedMethod"
      :aria-label="`Test ${selectedMethod.target}`"
      class="bielu-signalr-modal"
      maxWidth="720px"
      size="lg"
      :state="requestDialog">
      <div class="flex flex-col gap-4 text-c-1">
        <div class="flex items-center gap-3">
          <span :class="statePill({ connected: isConnected })">{{
            stateLabel
          }}</span>
          <span class="flex-1 text-xs text-c-3">{{
            isConnected
              ? 'Events from the hub show up below.'
              : 'Connects when you send the request.'
          }}</span>
          <ScalarButton
            size="sm"
            variant="outlined"
            @click="isConnected ? disconnect() : connect()">
            {{ isConnected ? 'Disconnect' : 'Connect' }}
          </ScalarButton>
        </div>
        <SignalRMethod
          v-model:args="invokeArgs[opKey(selectedMethod)]"
          :busy="!!busy[opKey(selectedMethod)]"
          :hubUrl="hubUrl"
          :method="selectedMethod"
          :result="results[opKey(selectedMethod)]"
          @reset="
            applyExample(
              selectedMethod,
              selectedMessageIndex[opKey(selectedMethod)] ?? 0,
            )
          "
          @send="testRequest(selectedMethod)" />
        <div>
          <h3 class="mt-0 mb-2 text-sm font-medium">Messages</h3>
          <SignalRLog :entries="log" />
        </div>
      </div>
    </ScalarModal>
  </section>
</template>

<!-- Not scoped: the utilities are scoped to the console element instead (see ../style.css). -->
<style src="../style.css"></style>
