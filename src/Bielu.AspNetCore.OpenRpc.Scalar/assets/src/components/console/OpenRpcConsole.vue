<script setup lang="ts">
import { ScalarButton } from '@scalar/components/button'
import { ScalarTextArea } from '@scalar/components/text-area'
import { stringify } from 'lossless-json'
import {
  computed,
  onBeforeUnmount,
  reactive,
  ref,
  shallowRef,
  watch,
} from 'vue'

import {
  sharedConnection,
  nextRequestId,
} from '../../helpers/jsonrpc-connections'
import { appendLog, type ConsoleLogEntry } from '../../helpers/jsonrpc-log'
import {
  canToggleParamShape,
  defaultParamShape,
  defaultVariables,
  initialParams,
  paramNames,
  parseParams,
  reshapeParams,
  structureOf,
  substituteVariables,
  toRequestParams,
  transportOf,
  unresolvedParams,
  type ParamShape,
} from '../../helpers/jsonrpc-request'
import {
  callOverHttp,
  serializeRequest,
  type CallOutcome,
  type FetchLike,
  type SocketEvent,
  type SocketFactory,
} from '../../helpers/jsonrpc-transport'
import { buildJsonRpcRequest, type JsonRpcRequest } from '../../helpers/request'
import {
  resolveRef,
  type ResolvedMethod,
  type UnresolvedReason,
} from '../../helpers/resolve'
import OpenRpcRef from '../OpenRpcRef.vue'
import OpenRpcConsoleLog from './OpenRpcConsoleLog.vue'
import OpenRpcConsoleResponse from './OpenRpcConsoleResponse.vue'
import OpenRpcConsoleServer from './OpenRpcConsoleServer.vue'

/**
 * Calls one method from the page. The server's URL scheme picks the transport: `ws://`/`wss://` share one
 * WebSocket per URL across every method and call, `http://`/`https://` `POST` each call. The method comes in
 * resolved by the method view (`resolveMethod`); the requests are built by its `buildJsonRpcRequest`.
 */
const props = defineProps<{
  /** The OpenRPC document, for the `$ref`s inside param schemas when building a skeleton. */
  document?: unknown
  method: ResolvedMethod
  /** Opens a WebSocket; the browser's by default. Tests pass a fake. */
  createSocket?: SocketFactory
  /** Sends an HTTP request; the browser's `fetch` by default. Tests pass a fake. */
  fetch?: FetchLike
  /** How long a call waits for its response, in milliseconds. */
  timeoutMs?: number
}>()

const json = (value: unknown) => stringify(value, null, 2) ?? ''

// Server, variables and the URL they make; editing the URL by hand overrides them until the server changes.
const serverIndex = ref(0)
const variables = ref<Record<string, string>>({})
const url = ref('')
const server = computed(() => props.method.servers[serverIndex.value])
watch(
  server,
  (value) => {
    variables.value = defaultVariables(value)
  },
  { immediate: true },
)
watch(
  [server, variables],
  ([value, values]) => {
    url.value = value?.url ? substituteVariables(value.url, values) : ''
  },
  { immediate: true },
)

const transport = computed(() => transportOf(url.value))

// The params editor, shaped by paramStructure: an object by name, an array by position.
const shape = ref<ParamShape>(defaultParamShape(props.method.paramStructure))
const canToggle = computed(() =>
  canToggleParamShape(props.method.paramStructure),
)
const exampleIndex = ref(0)
const paramsText = ref('')
const editorError = ref<string>()
const notification = ref(false)
const notificationOnly = computed(() => props.method.result === undefined)
const sendAsNotification = computed(
  () => notificationOnly.value || notification.value,
)
const names = computed(() => paramNames(props.method.params))

/** Params that are unresolved references: the console cannot tell their names or positions, so it does not send. */
const unresolved = computed(() => unresolvedParams(props.method))

/** Why a reference the prefill skipped could not be followed. */
const reasonOf = (ref: string): UnresolvedReason => {
  const resolution = resolveRef(props.document, ref)
  return resolution.ok ? 'missing' : resolution.reason
}

/** What the prefill could not take from the example pairing. */
const exampleGaps = ref<{ unresolved: string[]; external: string[] }>({
  unresolved: [],
  external: [],
})

const reset = () => {
  const initial = initialParams(
    props.document,
    props.method,
    shape.value,
    exampleIndex.value,
  )
  paramsText.value = json(initial.value)
  exampleGaps.value = {
    unresolved: initial.unresolved,
    external: initial.external,
  }
  editorError.value = undefined
}
// A document update keeps the console of a method that keeps its name, so a changed paramStructure resets the
// editor's shape before the params are rewritten in it.
watch(
  () => props.method,
  (method, previous) => {
    if (method.paramStructure !== previous?.paramStructure) {
      shape.value = defaultParamShape(method.paramStructure)
    }
    reset()
  },
  { immediate: true },
)
watch(exampleIndex, reset)

const toggleShape = () => {
  const next: ParamShape = shape.value === 'object' ? 'array' : 'object'
  const parsed = parseParams(paramsText.value, undefined)
  if (!parsed.ok) {
    editorError.value = parsed.error
    return
  }
  shape.value = next
  paramsText.value =
    parsed.value === undefined
      ? ''
      : json(reshapeParams(props.method.name, parsed.value, names.value, next))
  editorError.value = undefined
}

// The WebSocket for the current URL, shared with the other methods' consoles.
const connection = computed(() =>
  transport.value === 'websocket'
    ? sharedConnection(url.value, props.createSocket)
    : undefined,
)
const socketState = computed(() => connection.value?.state.value ?? 'idle')
const isOpen = computed(() => socketState.value === 'open')

const log = reactive<ConsoleLogEntry[]>([])
const outcome = shallowRef<CallOutcome>()
const checkOutcome = shallowRef<string>()
const busy = ref(false)

// A connection check speaks for the URL it called; another URL has not been checked.
watch(url, () => {
  checkOutcome.value = undefined
})

const onSocketEvent = (event: SocketEvent) => {
  switch (event.kind) {
    case 'notification':
      appendLog(
        log,
        'in',
        `${event.message.id === undefined ? 'Notification' : 'Request'} from the server: ${JSON.stringify(event.message)}`,
      )
      break
    case 'unmatched':
      appendLog(
        log,
        'in',
        `Answers no waiting call: ${JSON.stringify(event.message)}`,
      )
      break
    case 'malformed':
      appendLog(log, 'in', `Not JSON: ${event.text}`)
      break
    case 'state':
      appendLog(
        log,
        'note',
        `${event.state}${event.reason ? ` (${event.reason})` : ''}`,
      )
      break
  }
}

let unsubscribe: (() => void) | undefined
watch(
  connection,
  (value) => {
    unsubscribe?.()
    unsubscribe = value?.subscribe(onSocketEvent)
  },
  { immediate: true },
)
onBeforeUnmount(() => unsubscribe?.())

const connect = async (value = connection.value): Promise<boolean> => {
  if (!value) {
    return false
  }
  try {
    await value.socket.connect()
    return true
  } catch (error) {
    appendLog(
      log,
      'note',
      error instanceof Error ? error.message : String(error),
    )
    return false
  }
}

const disconnect = () => connection.value?.socket.close()

/**
 * Sends one message on the current transport, connecting the socket first when it is closed. The URL and
 * connection are taken when the call starts, so a URL edited while it connects cannot send it somewhere else.
 */
const send = async (request: JsonRpcRequest): Promise<CallOutcome> => {
  appendLog(log, 'out', serializeRequest(request))
  const target = url.value
  const kind = transport.value
  const shared = connection.value
  let result: CallOutcome
  if (kind === 'http') {
    result = await callOverHttp(target, request, {
      fetch: props.fetch,
      timeoutMs: props.timeoutMs,
    })
  } else if (kind === 'websocket' && shared) {
    if (!(await connect(shared))) {
      result = {
        kind: 'failure',
        message: `Could not connect to ${target}.`,
        durationMs: 0,
      }
    } else {
      result = await shared.socket.call(request, {
        timeoutMs: props.timeoutMs,
      })
    }
  } else {
    result = {
      kind: 'failure',
      message: 'The console calls ws://, wss://, http:// and https:// servers.',
      durationMs: 0,
    }
  }
  if (result.kind === 'result' || result.kind === 'error') {
    appendLog(log, 'in', JSON.stringify(result.response))
  } else if (result.kind === 'failure') {
    appendLog(log, 'note', result.message)
  }
  return result
}

const sendRequest = async () => {
  if (unresolved.value.length) {
    editorError.value = `Not sent: ${unresolved.value
      .map((param) => `param ${param.position} (${param.ref})`)
      .join(
        ', ',
      )} could not be resolved, so the console cannot tell its name or position.`
    return
  }
  const parsed = parseParams(paramsText.value, props.method.paramStructure)
  if (!parsed.ok) {
    editorError.value = parsed.error
    return
  }
  editorError.value = undefined
  busy.value = true
  try {
    outcome.value = await send(
      buildJsonRpcRequest(
        props.method.name,
        parsed.value ? toRequestParams(parsed.value, names.value) : [],
        parsed.value ? structureOf(parsed.value) : props.method.paramStructure,
        sendAsNotification.value ? null : nextRequestId(),
      ),
    )
  } finally {
    busy.value = false
  }
}

/** Calls `rpc.discover`, which an OpenRPC server answers with its document, to show the server is reachable. */
const checkConnection = async () => {
  busy.value = true
  const checked = url.value
  try {
    const result = await send(
      buildJsonRpcRequest('rpc.discover', [], 'either', nextRequestId()),
    )
    if (url.value !== checked) {
      return
    }
    if (result.kind === 'result') {
      const document = result.result as {
        info?: { title?: string; version?: string }
        methods?: unknown[]
      } | null
      const methods = Array.isArray(document?.methods)
        ? document.methods.length
        : 0
      checkOutcome.value = `Reachable: rpc.discover answered with ${document?.info?.title ?? 'a document'}${document?.info?.version ? ` ${document.info.version}` : ''}, ${methods} ${methods === 1 ? 'method' : 'methods'} (${result.durationMs} ms).`
    } else if (result.kind === 'error') {
      checkOutcome.value = `Reachable, but rpc.discover failed: ${result.error.code} ${result.error.message}.`
    } else {
      checkOutcome.value = `Not reachable: ${result.kind === 'failure' ? result.message : 'no response'}`
    }
  } finally {
    busy.value = false
  }
}

const clearLog = () => log.splice(0)
</script>

<template>
  <div class="bo-console mt-3 bielu-card">
    <p
      v-if="!method.servers.length"
      class="bo-console-no-server m-0 mb-3 text-sm text-c-3">
      This document lists no server for this method: enter a URL to call.
    </p>
    <OpenRpcConsoleServer
      v-model:serverIndex="serverIndex"
      v-model:url="url"
      v-model:variables="variables"
      :servers="method.servers" />

    <div class="mt-3 flex flex-wrap items-center gap-2">
      <span
        class="bo-console-transport bielu-pill bg-b-2 text-c-2"
        :data-transport="transport ?? 'none'"
        >{{
          transport === 'websocket'
            ? `WebSocket · ${socketState}`
            : transport === 'http'
              ? 'HTTP POST'
              : 'Unsupported URL'
        }}</span
      >
      <template v-if="transport === 'websocket'">
        <ScalarButton
          v-if="!isOpen"
          class="bo-console-connect"
          size="sm"
          variant="outlined"
          @click="connect()"
          >Connect</ScalarButton
        >
        <ScalarButton
          v-else
          class="bo-console-disconnect"
          size="sm"
          variant="outlined"
          @click="disconnect"
          >Disconnect</ScalarButton
        >
      </template>
      <ScalarButton
        class="bo-console-check"
        :disabled="!transport || busy"
        size="sm"
        variant="ghost"
        @click="checkConnection"
        >Check connection</ScalarButton
      >
      <span
        v-if="checkOutcome"
        class="bo-console-check-outcome text-xs text-c-2"
        >{{ checkOutcome }}</span
      >
    </div>

    <div class="mt-3 flex flex-wrap items-center justify-between gap-2">
      <span class="bielu-caption"
        >Params ({{
          shape === 'object' ? 'by name, an object' : 'by position, an array'
        }})</span
      >
      <div class="flex flex-wrap items-center gap-3 text-xxs">
        <select
          v-if="method.examples.length > 1"
          v-model.number="exampleIndex"
          aria-label="Example"
          class="bo-console-example bielu-select">
          <option
            v-for="(example, index) in method.examples"
            :key="index"
            :value="index">
            {{ (example.ok && example.value.name) || `Example ${index + 1}` }}
          </option>
        </select>
        <button
          v-if="canToggle"
          class="bo-console-shape cursor-pointer border-0 bg-transparent p-0 text-blue"
          type="button"
          @click="toggleShape">
          Send {{ shape === 'object' ? 'by position' : 'by name' }}
        </button>
        <button
          class="bo-console-reset cursor-pointer border-0 bg-transparent p-0 text-blue"
          type="button"
          @click="reset">
          ↺ Reset
        </button>
      </div>
    </div>
    <p
      v-if="unresolved.length"
      class="bo-console-unresolved m-0 mt-1.5 text-xs text-c-2">
      Cannot be sent until these params resolve:{{ ' '
      }}<template
        v-for="(param, index) in unresolved"
        :key="index"
        ><OpenRpcRef
          :reason="param.reason"
          :reference="param.ref" />{{ ' ' }}</template
      >
    </p>
    <p
      v-if="exampleGaps.unresolved.length || exampleGaps.external.length"
      class="bo-console-example-gaps m-0 mt-1.5 text-xs text-c-3">
      Left out of the prefill:{{ ' '
      }}<template
        v-for="ref in exampleGaps.unresolved"
        :key="ref"
        ><OpenRpcRef
          :reason="reasonOf(ref)"
          :reference="ref" />{{ ' ' }}</template
      ><code
        v-for="name in exampleGaps.external"
        :key="name"
        >{{ name }} (externalValue)</code
      >
    </p>
    <ScalarTextArea
      v-model="paramsText"
      aria-label="Params"
      class="bo-console-params mt-1.5 p-2.5 font-code text-sm"
      rows="6"
      spellcheck="false" />
    <p
      v-if="editorError"
      class="bo-console-editor-error m-0 mt-1.5 text-xs text-red"
      role="alert">
      {{ editorError }}
    </p>

    <div class="mt-2.5 flex flex-wrap items-center justify-between gap-2">
      <label class="flex items-center gap-1.5 text-xs text-c-2">
        <input
          class="bo-console-notification"
          type="checkbox"
          :checked="sendAsNotification"
          :disabled="notificationOnly"
          @change="notification = !notification" />
        Send as a notification (no id, no response)
      </label>
      <ScalarButton
        class="bo-console-send"
        :disabled="!transport || busy"
        size="sm"
        @click="sendRequest"
        >▶ Send</ScalarButton
      >
    </div>

    <OpenRpcConsoleResponse
      v-if="outcome"
      :outcome="outcome" />
    <OpenRpcConsoleLog
      :entries="log"
      @clear="clearLog" />
  </div>
</template>
