<script setup lang="ts">
import { renderMarkdown } from '@bielu/scalar-core/markdown'
import {
  computed,
  nextTick,
  onBeforeUnmount,
  onErrorCaptured,
  onMounted,
  ref,
  watch,
} from 'vue'

import { documentIdFrom } from '../helpers/format'
import { componentsSectionId, toMethodSections } from '../helpers/navigation'
import { methodEntries } from '../helpers/resolve'
import type {
  OpenRpcDocument,
  PluginEventBus,
  PluginNavigationEntry,
} from '../types'
import OpenRpcMethod from './OpenRpcMethod.vue'

/**
 * The content of an OpenRPC document in Scalar. Scalar renders it in place of its own introduction and content
 * tree, and hands it the props below (see `PluginDocumentType.content` in `@scalar/types`).
 */
const props = defineProps<{
  document?: OpenRpcDocument
  /** The workspace document name (the slug of the configured source). */
  documentName?: string
  /** The sidebar entries `traverse` built for this document. */
  navigation?: PluginNavigationEntry[]
  eventBus?: PluginEventBus
}>()

const root = ref<HTMLElement>()

/**
 * A part of the document that failed to render. The error stops at this boundary, so the rest of the document
 * still shows, with a note saying what is missing, instead of an empty page.
 */
const renderError = ref<string>()
onErrorCaptured((error) => {
  renderError.value = error instanceof Error ? error.message : String(error)
  console.error(
    '[bielu-openrpc] Part of the OpenRPC document could not be rendered.',
    error,
  )
  return false
})

const info = computed(() => props.document?.info)

const title = computed(
  () => info.value?.title || props.documentName || 'OpenRPC document',
)

// A non-string description (the document is not validated before it is shown) would make the Markdown renderer
// throw during this component's own render, which onErrorCaptured cannot catch.
const description = computed(() =>
  typeof info.value?.description === 'string'
    ? renderMarkdown(info.value.description)
    : '',
)

const servers = computed(() =>
  (Array.isArray(props.document?.servers) ? props.document.servers : []).filter(
    (server) => typeof server?.url === 'string',
  ),
)

const methods = computed(() =>
  toMethodSections(props.document, props.navigation ?? []),
)

/** The raw `methods` entries, lined up with `methods` by position. */
const entries = computed(() => methodEntries(props.document))

const documentId = computed(() => documentIdFrom(props.navigation ?? []))

const componentsId = computed(() => componentsSectionId(props.navigation ?? []))

const componentGroups = computed(() =>
  Object.entries(props.document?.components ?? {}).flatMap(([group, items]) =>
    items && typeof items === 'object' && Object.keys(items).length
      ? [{ group, count: Object.keys(items).length }]
      : [],
  ),
)

/**
 * Keeps the sidebar and URL in sync while scrolling, which Scalar leaves to the plugin: the active entry is
 * the last section (in document order) inside the top band of the viewport.
 */
let observer: IntersectionObserver | undefined
const visible = new Set<Element>()

const observeSections = () => {
  observer?.disconnect()
  visible.clear()
  if (!root.value || typeof IntersectionObserver === 'undefined') {
    return
  }
  const elements = Array.from(
    root.value.querySelectorAll<HTMLElement>('[data-nav-id]'),
  )
  observer = new IntersectionObserver(
    (records) => {
      for (const record of records) {
        if (record.isIntersecting) {
          visible.add(record.target)
        } else {
          visible.delete(record.target)
        }
      }
      const active = elements.filter((element) => visible.has(element)).pop()
      if (active?.dataset.navId) {
        props.eventBus?.emit('intersecting:nav-item', {
          id: active.dataset.navId,
        })
      }
    },
    { rootMargin: '0px 0px -70% 0px' },
  )
  elements.forEach((element) => observer!.observe(element))
}

onMounted(observeSections)
watch([methods, componentsId], () => nextTick(observeSections))
onBeforeUnmount(() => observer?.disconnect())
</script>

<template>
  <article
    ref="root"
    class="bielu-openrpc">
    <header class="bo-header">
      <div class="bo-kicker">
        OpenRPC {{ document?.openrpc }} · {{ methods.length }}
        {{ methods.length === 1 ? 'method' : 'methods' }}
      </div>
      <h1 class="bo-title">
        {{ title }}
        <span
          v-if="info?.version"
          class="bo-muted bo-version">
          {{ info.version }}
        </span>
      </h1>
      <div
        v-if="description"
        class="bo-markdown bo-description"
        v-html="description" />
      <p
        v-if="renderError"
        class="bo-render-error"
        role="alert">
        Part of this document could not be shown: {{ renderError }}
      </p>
    </header>

    <section
      v-if="servers.length"
      class="bo-servers-section">
      <h2 class="bo-section-title">Servers</h2>
      <ul class="bo-servers">
        <li
          v-for="(server, index) in servers"
          :key="index">
          <span
            v-if="server.name"
            class="bo-server-name">
            {{ server.name }}
          </span>
          <code>{{ server.url }}</code>
          <span
            v-if="server.summary"
            class="bo-muted">
            {{ server.summary }}
          </span>
        </li>
      </ul>
    </section>

    <p
      v-if="!methods.length"
      class="bo-muted">
      This document has no methods.
    </p>

    <section
      v-for="(section, index) in methods"
      :id="section.id"
      :key="section.id"
      class="bo-section bo-method"
      :data-nav-id="section.id">
      <OpenRpcMethod
        :document="document"
        :document-id="documentId"
        :entry="entries[index]"
        :fallback-name="section.method.name" />
    </section>

    <section
      v-if="componentsId"
      :id="componentsId"
      class="bo-section bo-components"
      :data-nav-id="componentsId">
      <h2 class="bo-section-title">Components</h2>
      <ul>
        <li
          v-for="entry in componentGroups"
          :key="entry.group">
          <code>{{ entry.group }}</code>: {{ entry.count }}
        </li>
      </ul>
    </section>
  </article>
</template>

<!-- The styles for every OpenRPC component, in src/styles/ (see ../style.css for why they live there). -->
<style src="../style.css"></style>
