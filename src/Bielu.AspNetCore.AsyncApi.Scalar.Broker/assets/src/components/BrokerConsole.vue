<script setup lang="ts">
import {
  authDocumentName,
  documentSlugOf,
  scopeConsole,
  type FailedDocument,
} from '@bielu/scalar-core'
import { ScalarButton } from '@scalar/components/button'
import { ScalarTextArea } from '@scalar/components/text-area'
import { ScalarTextInput } from '@scalar/components/text-input'
import { cva } from '@scalar/use-hooks/useBindCx'
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'

import { getAuthState, resolveBrokerAuth } from '../auth'
import type { BrokerDocumentModel } from '../broker-bindings'
import { loadBrokerDocuments } from '../broker-bindings'
import { loadConnections, publish, tail } from '../broker-client'
import { resolveDocuments } from '../discovery'
import { BROKER_PLUGIN_NAME } from '../plugin'
import type {
  BrokerChannelModel,
  BrokerConnection,
  BrokerDocumentRef,
} from '../types'

// `options` is the Scalar configuration Scalar binds to the element; `documents` is an optional
// explicit override. Documents are otherwise auto-discovered from `options.sources`.
const props = defineProps<{
  options?: Record<string, any>
  documents?: BrokerDocumentRef[]
  /** The documents Scalar shows: the console is only there in the ones it is about. */
  pageDocuments?: BrokerDocumentRef[]
}>()

/** A message received while listening, or one published from here. */
type LogEntry = {
  id: number
  time: string
  dir: 'in' | 'out'
  key?: string
  position: string
  /** The payload on one line, for the list. */
  preview: string
  /** The payload as shown when opened: indented when it is JSON. */
  payload: string
  headers: [string, string][]
}

/** What was typed for a channel, kept so looking at another one and back loses nothing. */
type Draft = { payload: string; key: string }

/** What happened on a channel over one connection: another connection is another broker, with its own messages. */
type Activity = {
  log: LogEntry[]
  error?: string
  published?: string
}

const rootEl = ref<HTMLElement | null>(null)
const loading = ref(true)
const error = ref<string | null>(null)
/** The documents it is about where it is, the one Scalar shows first. */
const models = ref<BrokerDocumentModel[]>([])
const failures = ref<FailedDocument[]>([])
const connections = ref<BrokerConnection[]>([])
const selectedChannelKey = ref<string | null>(null)
const selectedConnection = ref<string | null>(null)
const publishing = ref(false)
/** The channel and connection being listened to, as an {@link activityKey}. */
const listeningTo = ref<string | null>(null)
const drafts = reactive<Record<string, Draft>>({})
const activities = reactive<Record<string, Activity>>({})

let controller: AbortController | null = null
let nextId = 0

const channelKey = (channel: BrokerChannelModel) =>
  `${channel.documentName}:${channel.id}`

const channels = computed(() => models.value.flatMap((model) => model.channels))
const channel = computed<BrokerChannelModel | null>(
  () =>
    channels.value.find(
      (candidate) => channelKey(candidate) === selectedChannelKey.value,
    ) ??
    channels.value[0] ??
    null,
)
const draft = computed(() =>
  channel.value ? drafts[channelKey(channel.value)] : undefined,
)

/**
 * Connections whose protocol matches the selected channel's bindings. There is deliberately no
 * fallback to the other connections: the bridge addresses whatever channel it is handed, so offering
 * a Kafka connection for an MQTT channel would publish to a Kafka topic named after the MQTT topic.
 */
const usableConnections = computed(() =>
  connections.value.filter(
    (connection) => connection.protocol === channel.value?.protocol,
  ),
)
const connection = computed(
  () =>
    usableConnections.value.find(
      ({ name }) => name === selectedConnection.value,
    ) ??
    usableConnections.value[0] ??
    null,
)

const activityKey = (target: BrokerChannelModel) =>
  `${channelKey(target)}\n${connection.value?.name ?? ''}`
const activity = computed(() =>
  channel.value ? activities[activityKey(channel.value)] : undefined,
)
const listening = computed(
  () => !!channel.value && listeningTo.value === activityKey(channel.value),
)

// cva recipes, like Scalar's components. Class names are written out in full, so Tailwind finds them
// when it scans this file for the utilities to generate.
const channelItem = cva({
  base: 'flex w-full cursor-pointer items-center gap-2 rounded border-0 px-2.5 py-1.5 text-left hover:bg-b-2',
  variants: {
    selected: {
      true: 'bg-b-2 text-c-1',
      false: 'bg-transparent text-c-2',
    },
  },
})
const statusPill = cva({
  base: 'bielu-pill',
  variants: {
    connected: {
      true: 'bg-green/16 text-green',
      false: 'bg-orange/16 text-orange',
    },
  },
})
const directionTag = cva({
  base: 'bielu-tag',
  variants: {
    dir: { in: 'bg-green/16 text-green', out: 'bg-blue/16 text-blue' },
  },
})

const messageOf = (cause: unknown) =>
  cause instanceof Error ? cause.message : String(cause)

function authOf(target: BrokerChannelModel | null) {
  const model = models.value.find(({ name }) => name === target?.documentName)
  // The name Scalar keeps the credentials for this document under, if they are for it.
  const authName =
    model &&
    authDocumentName(
      model.name,
      resolveDocuments(props.options, props.documents),
      props.pageDocuments,
      documentSlugOf(rootEl.value),
    )
  return resolveBrokerAuth(
    authName ?? '',
    authName ? model?.securitySchemes : undefined,
    getAuthState(),
  )
}

const positionOf = (message: {
  partition?: number | null
  offset?: number | null
}) =>
  message.partition != null
    ? `partition ${message.partition} · offset ${message.offset}`
    : ''

function addToLog(
  target: Activity,
  dir: LogEntry['dir'],
  message: {
    payload: string
    timestamp?: string
    key?: string | null
    headers?: Record<string, string>
    partition?: number | null
    offset?: number | null
  },
): void {
  let payload = message.payload
  let preview = message.payload
  try {
    const value: unknown = JSON.parse(message.payload)
    payload = JSON.stringify(value, null, 2)
    preview = JSON.stringify(value)
  } catch {
    // Not JSON: shown as it came.
  }
  const sent = message.timestamp ? new Date(message.timestamp) : new Date()
  target.log.unshift({
    id: nextId++,
    time: (Number.isNaN(sent.getTime())
      ? new Date()
      : sent
    ).toLocaleTimeString(),
    dir,
    key: message.key || undefined,
    position: positionOf(message),
    preview,
    payload,
    headers: Object.entries(message.headers ?? {}),
  })
  // A busy topic would grow this without bound; the console is a tail, not an archive.
  target.log.splice(200)
}

async function onPublish(): Promise<void> {
  const target = channel.value
  const current = activity.value
  // ScalarButton's `disabled` only sets aria-disabled, so a click still lands here.
  if (
    !target ||
    !current ||
    !draft.value ||
    !connection.value ||
    publishing.value
  ) {
    return
  }
  publishing.value = true
  current.error = undefined
  current.published = undefined
  const { payload, key } = draft.value
  const where = activityKey(target)
  try {
    const receipt = await publish(
      '',
      authOf(target),
      connection.value.name,
      target.address,
      payload,
      key || undefined,
    )
    current.published = ['Published', positionOf(receipt)]
      .filter(Boolean)
      .join(' · ')
    // While listening, the message comes back from the broker by itself.
    if (listeningTo.value !== where) {
      addToLog(current, 'out', { ...receipt, payload, key })
    }
  } catch (cause) {
    current.error = messageOf(cause)
  } finally {
    publishing.value = false
  }
}

function stopListening(): void {
  controller?.abort()
  controller = null
  listeningTo.value = null
}

async function listen(): Promise<void> {
  const target = channel.value
  const current = activity.value
  if (!target || !current || !connection.value) {
    return
  }
  stopListening()
  const own = new AbortController()
  controller = own
  listeningTo.value = activityKey(target)
  current.error = undefined
  try {
    for await (const message of tail(
      '',
      authOf(target),
      connection.value.name,
      target.address,
      own.signal,
    )) {
      addToLog(current, 'in', message)
    }
  } catch (cause) {
    if (!own.signal.aborted) {
      current.error = messageOf(cause)
    }
  } finally {
    if (controller === own) {
      stopListening()
    }
  }
}

function resetPayload(): void {
  if (channel.value && draft.value) {
    draft.value.payload = channel.value.example ?? ''
  }
}

async function load(): Promise<void> {
  loading.value = true
  error.value = null
  try {
    const documents = resolveDocuments(props.options, props.documents)
    const failed: FailedDocument[] = []
    const loaded = await loadBrokerDocuments(documents, failed)
    const scope = scopeConsole(BROKER_PLUGIN_NAME, rootEl.value, {
      documents,
      found: loaded.map(({ name }) => name),
      failed,
      pageDocuments: props.pageDocuments,
    })
    failures.value = scope.failures
    models.value =
      scope.documentNames?.flatMap((name) =>
        loaded.filter((model) => model.name === name),
      ) ?? loaded
    for (const item of models.value.flatMap((model) => model.channels)) {
      drafts[channelKey(item)] ??= { payload: item.example ?? '', key: '' }
    }
    // Hidden, there is nobody to list the connections for.
    if (scope.visible) {
      connections.value = await loadConnections('', authOf(channel.value))
    }
  } catch (cause) {
    error.value = messageOf(cause)
    scopeConsole(BROKER_PLUGIN_NAME, rootEl.value)
  } finally {
    loading.value = false
  }
}

// Listening is to one channel on one connection: showing another one ends it.
watch(
  () => channel.value && activityKey(channel.value),
  (key) => {
    stopListening()
    if (key) {
      activities[key] ??= { log: [] }
    }
  },
)

onMounted(() => void load())
// Listening holds an open HTTP response; leaving it running after the console unmounts would leak both
// the request and the broker consumer behind it.
onBeforeUnmount(stopListening)
</script>

<template>
  <section
    ref="rootEl"
    class="bielu-broker mx-auto mt-8 max-w-[calc(var(--refs-content-max-width,1540px)+120px)] px-[24px] pt-10 pb-12 font-sans text-base text-c-1 min-[1000px]:px-[60px]">
    <header class="mb-5 flex flex-wrap items-center gap-3">
      <h2 class="m-0 text-[24px] font-[600]">Broker</h2>
      <template v-if="channel && !loading && !error">
        <label
          v-if="usableConnections.length > 1"
          class="flex items-center gap-2">
          <span class="bielu-caption">Connection</span>
          <select
            class="bielu-select text-sm"
            :value="connection?.name"
            @change="
              selectedConnection = ($event.target as HTMLSelectElement).value
            ">
            <option
              v-for="item in usableConnections"
              :key="item.name"
              :value="item.name">
              {{ item.name }} · {{ item.endpoint }}
            </option>
          </select>
        </label>
        <template v-else>
          <span :class="statusPill({ connected: !!connection })">{{
            connection?.name ?? `no ${channel.protocol} connection`
          }}</span>
          <code
            v-if="connection"
            class="font-code text-xs text-c-3"
            >{{ connection.endpoint }}</code
          >
        </template>
      </template>
    </header>

    <div
      v-if="!loading && !error && failures.length > 0"
      class="mb-3.5 flex flex-wrap items-center gap-3 bielu-card">
      <div class="flex-1 text-sm text-red">
        <p
          v-for="failure in failures"
          :key="failure.name"
          class="m-0">
          Could not load {{ failure.name }}: {{ failure.reason }}.
        </p>
      </div>
      <ScalarButton
        size="sm"
        variant="outlined"
        @click="load"
        >Try again</ScalarButton
      >
    </div>
    <p
      v-if="loading"
      class="text-c-3">
      Loading broker channels…
    </p>
    <div
      v-else-if="error"
      class="flex flex-wrap items-center gap-3 bielu-card">
      <p class="m-0 flex-1 text-sm text-red">{{ error }}</p>
      <ScalarButton
        size="sm"
        variant="outlined"
        @click="load"
        >Try again</ScalarButton
      >
    </div>
    <p
      v-else-if="!channel && failures.length === 0"
      class="text-c-3">
      No channels with <code>kafka</code>, <code>mqtt</code> or
      <code>amqp</code> bindings were found in the AsyncAPI document(s).
    </p>

    <div
      v-else-if="channel && draft && activity"
      class="grid grid-cols-1 overflow-hidden rounded-lg border border-border bg-b-1 min-[60rem]:grid-cols-[14rem_1fr]">
      <nav
        aria-label="Channels"
        class="max-h-48 overflow-y-auto border-b border-b-border p-2 min-[60rem]:max-h-[36rem] min-[60rem]:border-r min-[60rem]:border-b-0 min-[60rem]:border-r-border">
        <button
          v-for="item in channels"
          :key="channelKey(item)"
          :aria-current="item === channel || undefined"
          :class="channelItem({ selected: item === channel })"
          type="button"
          @click="selectedChannelKey = channelKey(item)">
          <span class="min-w-0 flex-1 font-code text-xs wrap-anywhere">{{
            item.address
          }}</span>
          <span
            v-if="listeningTo === activityKey(item)"
            aria-label="Listening"
            class="h-1.5 w-1.5 shrink-0 rounded-full bg-green"
            role="img" />
          <span class="bielu-tag bg-b-3 text-c-3 uppercase">{{
            item.protocol
          }}</span>
        </button>
      </nav>

      <div class="min-w-0">
        <div class="border-b border-b-border px-4 py-3">
          <div class="font-code text-sm font-medium wrap-anywhere">
            {{ channel.address }}
          </div>
          <p
            v-if="channel.description"
            class="mt-1 mb-0 text-sm text-c-2">
            {{ channel.description }}
          </p>
          <p
            v-if="!connection"
            class="mt-2 mb-0 text-sm text-orange">
            The server has no <code>{{ channel.protocol }}</code> connection, so
            this channel can't be used from here. Add one with
            <code>AddScalarBrokerBridge</code>; only Kafka has a ready-made
            driver.
          </p>
        </div>

        <div class="grid grid-cols-1 min-[80rem]:grid-cols-2">
          <!-- Publish -->
          <form
            class="flex min-w-0 flex-col gap-3 border-b border-b-border p-4 min-[80rem]:border-r min-[80rem]:border-b-0 min-[80rem]:border-r-border"
            @submit.prevent="onPublish">
            <div class="flex h-7 items-center justify-between">
              <h3 class="m-0 text-sm font-medium">Publish a message</h3>
              <button
                v-if="channel.example && draft.payload !== channel.example"
                class="cursor-pointer border-0 bg-transparent p-0 text-xs text-c-3 hover:text-c-1"
                type="button"
                @click="resetPayload">
                Reset to example
              </button>
            </div>
            <label class="flex flex-col gap-1">
              <span class="bielu-caption">Key</span>
              <ScalarTextInput
                v-model="draft.key"
                class="px-2 py-1.5 font-code text-xs"
                placeholder="Optional" />
            </label>
            <label class="flex flex-col gap-1">
              <span class="bielu-caption">Payload</span>
              <ScalarTextArea
                v-model="draft.payload"
                class="p-2.5 font-code text-xs"
                rows="12"
                spellcheck="false" />
            </label>
            <div class="flex flex-wrap items-center gap-3">
              <ScalarButton
                :disabled="publishing || !connection"
                size="sm"
                type="submit">
                {{ publishing ? 'Publishing…' : 'Publish' }}
              </ScalarButton>
              <span
                v-if="activity.published"
                class="text-xs text-green"
                role="status"
                >{{ activity.published }}</span
              >
            </div>
          </form>

          <!-- Messages -->
          <div class="flex min-w-0 flex-col gap-3 p-4">
            <div class="flex h-7 items-center gap-3">
              <h3 class="m-0 flex-1 text-sm font-medium">
                Messages
                <span
                  v-if="activity.log.length"
                  class="font-normal text-c-3"
                  >{{ activity.log.length }}</span
                >
              </h3>
              <button
                v-if="activity.log.length"
                class="cursor-pointer border-0 bg-transparent p-0 text-xs text-c-3 hover:text-c-1"
                type="button"
                @click="activity.log = []">
                Clear
              </button>
              <ScalarButton
                :disabled="!connection"
                size="sm"
                variant="outlined"
                @click="listening ? stopListening() : listen()">
                <span
                  v-if="listening"
                  aria-hidden="true"
                  class="mr-1.5 inline-block h-1.5 w-1.5 rounded-full bg-green" />
                {{ listening ? 'Stop listening' : 'Listen' }}
              </ScalarButton>
            </div>
            <p
              v-if="activity.error"
              class="m-0 text-sm wrap-anywhere text-red"
              role="alert">
              {{ activity.error }}
            </p>
            <p
              v-if="!activity.log.length"
              class="m-0 flex flex-1 items-center justify-center rounded border border-dashed border-border px-4 py-12 text-center text-sm text-c-3">
              {{
                listening
                  ? 'Listening. Messages show up here as they arrive.'
                  : 'Listen to see messages as they arrive.'
              }}
            </p>
            <ol
              v-else
              class="m-0 max-h-[26rem] list-none overflow-y-auto rounded border border-border p-0">
              <li
                v-for="entry in activity.log"
                :key="entry.id"
                class="border-b border-b-border last:border-b-0">
                <details>
                  <summary
                    class="flex cursor-pointer items-center gap-2 px-2.5 py-1.5 text-xs hover:bg-b-2">
                    <span class="shrink-0 text-c-3 tabular-nums">{{
                      entry.time
                    }}</span>
                    <span :class="directionTag({ dir: entry.dir })">{{
                      entry.dir === 'in' ? 'RECEIVED' : 'SENT'
                    }}</span>
                    <span class="min-w-0 flex-1 truncate font-code text-c-2">{{
                      entry.preview
                    }}</span>
                  </summary>
                  <div class="px-2.5 pb-2.5">
                    <p
                      v-if="entry.key || entry.position"
                      class="mt-1 mb-2 text-xs text-c-3">
                      <template v-if="entry.key">
                        key
                        <code class="font-code text-c-2">{{ entry.key }}</code>
                      </template>
                      <template v-if="entry.key && entry.position">
                        ·
                      </template>
                      {{ entry.position }}
                    </p>
                    <p
                      v-for="[name, value] in entry.headers"
                      :key="name"
                      class="my-1 font-code text-xs wrap-anywhere text-c-3">
                      {{ name }}: {{ value }}
                    </p>
                    <pre
                      class="m-0 rounded bg-b-2 p-2.5 font-code text-xs wrap-anywhere whitespace-pre-wrap"
                      >{{ entry.payload }}</pre>
                  </div>
                </details>
              </li>
            </ol>
          </div>
        </div>
      </div>
    </div>
  </section>
</template>

<!-- Not scoped: the utilities are scoped to the console element instead (see ../style.css). -->
<style src="../style.css"></style>
