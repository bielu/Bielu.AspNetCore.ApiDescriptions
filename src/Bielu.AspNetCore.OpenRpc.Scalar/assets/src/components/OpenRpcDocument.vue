<script setup lang="ts">
import { renderMarkdown } from '@bielu/scalar-core/markdown'
import {
  computed,
  nextTick,
  onBeforeUnmount,
  onErrorCaptured,
  onMounted,
  provide,
  ref,
  watch,
} from 'vue'

import { componentCount, componentGroups } from '../helpers/components'
import { documentIdFrom } from '../helpers/format'
import { NAVIGATE_KEY, scrollToId } from '../helpers/navigate'
import {
  ancestorsOf,
  componentsSectionId,
  toMethodSections,
} from '../helpers/navigation'
import { componentOf, isReference, methodEntries } from '../helpers/resolve'
import { filterEntries, filterSummary, searchEntries } from '../helpers/search'
import type {
  OpenRpcDocument,
  PluginEventBus,
  PluginNavigationEntry,
} from '../types'
import OpenRpcComponents from './OpenRpcComponents.vue'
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

const groups = computed(() =>
  documentId.value ? componentGroups(props.document, documentId.value) : [],
)

/** The method section each `#/components/methods/<name>` entry of `methods` is shown as, by component name. */
const methodIds = computed(() =>
  Object.fromEntries(
    methods.value.flatMap((section, index) => {
      const entry = entries.value[index]
      const component = isReference(entry) ? componentOf(entry.$ref) : undefined
      return component?.group === 'methods'
        ? [[component.name, section.id]]
        : []
    }),
  ),
)

/** The text in the filter box; `filter` is what it leaves, everything when empty. */
const query = ref('')
const filter = computed(() =>
  filterEntries(
    searchEntries(props.document, methods.value, entries.value, groups.value),
    query.value,
  ),
)
const shown = (id: string) => !filter.value || filter.value.ids.has(id)

/**
 * Opens a section by id through Scalar's navigation, as a sidebar click does: methods, the components page and
 * every component are sidebar entries, so Scalar scrolls there, expands the sidebar to the entry, selects it and
 * updates the URL. A section the filter hides is shown first, by clearing the filter: a link must never lead
 * nowhere.
 */
const navigate = async (id: string) => {
  if (!shown(id)) {
    query.value = ''
    await nextTick()
  }
  if (props.eventBus) {
    props.eventBus.emit('scroll-to:nav-item', { id })
  } else {
    scrollToId(id)
  }
}
provide(NAVIGATE_KEY, navigate)

/** The parents of each nested sidebar entry (a component's group and the components entry). */
const ancestors = computed(() => ancestorsOf(props.navigation ?? []))

/** The entry whose parents were last expanded, so they are expanded once per entry, not on every scroll step. */
let expandedFor: string | undefined

/** Whether the page is scrolled to its end, where the last sections can no longer reach the top band. */
const atPageEnd = () =>
  window.scrollY > 0 &&
  window.innerHeight + window.scrollY >=
    document.documentElement.scrollHeight - 2

/** Whether a section shows anywhere in the viewport. */
const onScreen = (element: HTMLElement) => {
  const rect = element.getBoundingClientRect()
  return rect.height > 0 && rect.top < window.innerHeight && rect.bottom > 0
}

/**
 * Keeps the sidebar and URL in sync while scrolling, which Scalar leaves to the plugin: the active entry is
 * the last section (in document order) inside the top band of the viewport, or at the end of the page, where
 * the last sections never reach that band, the last one on screen (so a link or deep link to one of them keeps
 * it selected). A component's entry sits in collapsed groups, which Scalar does not open for an entry in view,
 * so its parents are opened first.
 *
 * The observer reports only sections crossing the band's edge, so reaching the end of the page while every section
 * stays in or out of the band reports nothing: a scroll listener checks for the page end too.
 */
let observer: IntersectionObserver | undefined
const visible = new Set<Element>()
let sections: HTMLElement[] = []

const select = () => {
  const active = atPageEnd()
    ? sections.filter(onScreen).pop()
    : sections.filter((element) => visible.has(element)).pop()
  const id = active?.dataset.navId
  if (id) {
    if (id !== expandedFor) {
      expandedFor = id
      for (const parent of ancestors.value.get(id) ?? []) {
        props.eventBus?.emit('toggle:nav-item', { id: parent, open: true })
      }
    }
    props.eventBus?.emit('intersecting:nav-item', { id })
  }
}

/** The page end selects the last section on screen; one check per frame, however many scroll events it gets. */
let frame: number | undefined
const onScroll = () => {
  if (frame !== undefined) {
    return
  }
  frame = requestAnimationFrame(() => {
    frame = undefined
    if (atPageEnd()) {
      select()
    }
  })
}

const observeSections = () => {
  observer?.disconnect()
  visible.clear()
  if (!root.value || typeof IntersectionObserver === 'undefined') {
    return
  }
  sections = Array.from(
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
      select()
    },
    { rootMargin: '0px 0px -70% 0px' },
  )
  sections.forEach((element) => observer!.observe(element))
}

onMounted(() => {
  observeSections()
  window.addEventListener('scroll', onScroll, { passive: true })
})
watch([methods, groups], () => nextTick(observeSections))
onBeforeUnmount(() => {
  observer?.disconnect()
  window.removeEventListener('scroll', onScroll)
  if (frame !== undefined) {
    cancelAnimationFrame(frame)
  }
})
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
        class="bo-markdown markdown bo-description"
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

    <div
      v-if="methods.length || groups.length"
      class="bo-filter"
      role="search">
      <input
        v-model="query"
        aria-label="Filter methods and components"
        class="bo-filter-input"
        placeholder="Filter methods and components"
        type="search" />
      <span
        aria-live="polite"
        class="bo-muted">
        <template v-if="filter">{{ filterSummary(filter) }}</template>
      </span>
    </div>
    <p
      v-if="filter && filter.ids.size === 0"
      class="bo-muted bo-filter-empty">
      No method or component matches “{{ query }}”.
    </p>

    <section
      v-for="(section, index) in methods"
      v-show="shown(section.id)"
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
      v-if="componentsId && documentId"
      v-show="!filter || filter.matchingComponents > 0"
      :id="componentsId"
      class="bo-section bo-components"
      :data-nav-id="componentsId">
      <h2 class="bo-section-title">
        Components
        <span class="bo-muted bo-component-count">{{
          componentCount(groups)
        }}</span>
      </h2>
      <OpenRpcComponents
        :document="document"
        :document-id="documentId"
        :filter="filter"
        :groups="groups"
        :method-ids="methodIds" />
    </section>
  </article>
</template>

<!-- The styles for every OpenRPC component, in src/styles/ (see ../style.css for why they live there). -->
<style src="../style.css"></style>
