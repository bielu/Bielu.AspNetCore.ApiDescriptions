<script setup lang="ts">
import { renderMarkdown } from '@bielu/scalar-core/markdown'
import { Badge as ScalarBadge } from '@scalar/blocks/shared'
import { computed } from 'vue'

import {
  componentAnchor,
  formatJson,
  paramStructureText,
} from '../helpers/format'
import { componentOf, resolveMethod } from '../helpers/resolve'
import OpenRpcMethodDescriptor from './OpenRpcMethodDescriptor.vue'
import OpenRpcMethodExample from './OpenRpcMethodExample.vue'
import OpenRpcMethodExtensions from './OpenRpcMethodExtensions.vue'
import OpenRpcRef from './OpenRpcRef.vue'
import OpenRpcTryIt from './console/OpenRpcTryIt.vue'

/**
 * One method of an OpenRPC document: name, summary, description, deprecation, tags, how it takes its params,
 * the params in order, the result, the errors, the servers it overrides the document's with, its example
 * pairings with the requests they make, its links and its extensions. Every reference is resolved; one that
 * cannot be is shown as unresolved in its place.
 */
const props = defineProps<{
  document: unknown
  /** The entry of the document's `methods`: a Method Object or a reference to one. */
  entry: unknown
  /** The name the sidebar shows, used while the method itself cannot be resolved. */
  fallbackName: string
  /** The id the sidebar entries are prefixed with, for links into the components. */
  documentId?: string
}>()

const resolution = computed(() => resolveMethod(props.document, props.entry))

const method = computed(() =>
  resolution.value.ok ? resolution.value.value : undefined,
)

/** Where the anchor of a component reference points, when the reference is one. */
const anchorOf = (ref: string | undefined) => {
  const component = ref ? componentOf(ref) : undefined
  return component && props.documentId
    ? componentAnchor(props.documentId, component.group, component.name)
    : undefined
}

const description = computed(() => renderMarkdown(method.value?.description))
</script>

<template>
  <div class="bo-method-body">
    <h2 class="bo-section-title bo-method-title">
      <code>{{ method?.name || fallbackName }}</code>{{ ' '
      }}<ScalarBadge
        v-if="method?.deprecated"
        class="bo-badge bo-deprecated"
        color="var(--scalar-color-orange)"
        >deprecated</ScalarBadge
      >
    </h2>

    <OpenRpcRef
      v-if="!resolution.ok"
      :reason="resolution.reason"
      :reference="resolution.ref" />

    <template v-if="method">
      <p
        v-if="method.summary"
        class="bo-muted bo-method-summary">
        {{ method.summary }}
      </p>
      <p
        v-if="resolution.ok && resolution.ref"
        class="bo-muted bo-defined-at">
        Defined at{{ ' '
        }}<OpenRpcRef
          :anchor="anchorOf(resolution.ref)"
          :reference="resolution.ref" />
      </p>
      <div
        v-if="method.tags.length"
        class="bo-badges bo-tags">
        <template
          v-for="(tag, index) in method.tags"
          :key="index">
          <ScalarBadge
            v-if="tag.ok"
            class="bo-badge bo-tag"
            :title="tag.value.summary ?? tag.value.description"
            >{{ tag.value.name ?? tag.ref }}</ScalarBadge
          >
          <OpenRpcRef
            v-else
            :reason="tag.reason"
            :reference="tag.ref" />
        </template>
      </div>
      <div
        v-if="description"
        class="bo-markdown markdown bo-description"
        v-html="description" />

      <div class="bo-param-structure">
        <span class="bo-label">Param structure</span>{{ ' '
        }}<code>{{ method.paramStructure }}</code
        >{{ ' '
        }}<span class="bo-muted">{{
          paramStructureText(method.paramStructure)
        }}</span>
      </div>

      <div
        v-if="method.serversOverridden"
        class="bo-method-servers">
        <h3 class="bo-subtitle">Servers</h3>
        <p class="bo-muted">
          This method is served here, instead of at the document's servers.
        </p>
        <ul class="bo-servers">
          <li
            v-for="(server, index) in method.servers"
            :key="index">
            <span
              v-if="server.name"
              class="bo-server-name"
              >{{ server.name }}</span>{{ ' ' }}<code>{{ server.url }}</code
            >{{ ' '
            }}<span
              v-if="server.summary"
              class="bo-muted"
              >{{ server.summary }}</span
            >
          </li>
        </ul>
      </div>

      <h3 class="bo-subtitle">Params</h3>
      <p
        v-if="!method.params.length"
        class="bo-muted">
        This method takes no params.
      </p>
      <ol
        v-else
        class="bo-descriptors bo-params">
        <li
          v-for="(param, index) in method.params"
          :key="index">
          <OpenRpcMethodDescriptor
            :descriptor="param"
            :document="document"
            :document-id="documentId"
            param />
        </li>
      </ol>

      <h3 class="bo-subtitle">Result</h3>
      <p
        v-if="!method.result"
        class="bo-muted bo-notification">
        No result: this method is a notification, sent without an id and never
        answered.
      </p>
      <OpenRpcMethodDescriptor
        v-else
        class="bo-result"
        :descriptor="method.result"
        :document="document"
        :document-id="documentId" />

      <template v-if="method.errors.length">
        <h3 class="bo-subtitle">Errors</h3>
        <ul class="bo-errors">
          <li
            v-for="(error, index) in method.errors"
            :key="index"
            class="bo-error">
            <OpenRpcRef
              v-if="!error.ok"
              :reason="error.reason"
              :reference="error.ref" />
            <template v-else>
              <div class="bo-error-heading">
                <code class="bo-error-code">{{ error.value.code }}</code>{{ ' '
                }}<span>{{ error.value.message }}</span
                >{{ ' '
                }}<span
                  v-if="error.ref"
                  class="bo-muted"
                  >from
                  <OpenRpcRef
                    :anchor="anchorOf(error.ref)"
                    :reference="error.ref"
                /></span>
              </div>
              <div
                v-if="error.value.data !== undefined"
                class="bo-error-data">
                <span class="bo-label">Data</span>
                <pre
                  class="bo-code"><code>{{ formatJson(error.value.data) }}</code></pre>
              </div>
              <OpenRpcMethodExtensions :of="error.value" />
            </template>
          </li>
        </ul>
      </template>

      <template v-if="method.examples.length">
        <h3 class="bo-subtitle">Examples</h3>
        <div class="bo-examples">
          <template
            v-for="(pairing, index) in method.examples"
            :key="index">
            <OpenRpcMethodExample
              v-if="pairing.ok"
              :method="method"
              :pairing="pairing.value" />
            <OpenRpcRef
              v-else
              :reason="pairing.reason"
              :reference="pairing.ref" />
          </template>
        </div>
      </template>

      <template v-if="method.links.length">
        <h3 class="bo-subtitle">Links</h3>
        <ul class="bo-links">
          <li
            v-for="(link, index) in method.links"
            :key="index"
            class="bo-link">
            <OpenRpcRef
              v-if="!link.ok"
              :reason="link.reason"
              :reference="link.ref" />
            <template v-else>
              <div class="bo-link-heading">
                <span class="bo-link-name">{{ link.value.name }}</span>{{ ' '
                }}<span
                  v-if="link.value.method"
                  class="bo-muted"
                  >calls <code>{{ link.value.method }}</code></span
                >{{ ' '
                }}<span
                  v-if="link.value.server?.url"
                  class="bo-muted"
                  >at <code>{{ link.value.server.url }}</code></span
                >
              </div>
              <p
                v-if="link.value.summary"
                class="bo-muted">
                {{ link.value.summary }}
              </p>
              <div
                v-if="link.value.description"
                class="bo-markdown markdown"
                v-html="renderMarkdown(link.value.description)" />
              <pre
                v-if="link.value.params !== undefined"
                class="bo-code"><code>{{ formatJson(link.value.params) }}</code></pre>
              <OpenRpcMethodExtensions :of="link.value" />
            </template>
          </li>
        </ul>
      </template>

      <OpenRpcMethodExtensions :of="method.source" />

      <OpenRpcTryIt
        :document="document"
        :method="method" />
    </template>
  </div>
</template>
