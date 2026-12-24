<script setup lang="ts">
import { renderMarkdown } from '@bielu/scalar-core/markdown'
import { computed } from 'vue'

import type { ComponentItem } from '../helpers/components'
import { formatJson, refAnchor } from '../helpers/format'
import {
  isReference,
  resolveList,
  resolveValue,
  type OpenRpcContentDescriptor,
  type OpenRpcExample,
} from '../helpers/resolve'
import { describeSchema } from '../helpers/schema'
import OpenRpcMethodDescriptor from './OpenRpcMethodDescriptor.vue'
import OpenRpcMethodExtensions from './OpenRpcMethodExtensions.vue'
import OpenRpcRef from './OpenRpcRef.vue'
import OpenRpcSchema from './OpenRpcSchema.vue'

/**
 * One component on the components page, drawn as its group draws it: a schema as a schema, a content descriptor
 * as a param, an error by its code and message, an example by its value (or a link to its `externalValue`), an
 * example pairing by its params and result (each the same way), a link by the method it calls, a tag by its name; anything else as JSON. A component that is itself a
 * reference says what it refers to (a link), or shows the unresolved marker in its place.
 */
const props = defineProps<{
  document: unknown
  documentId: string
  group: string
  item: ComponentItem
  /** The id of the method section a `methods` component is listed as, when the document lists it. */
  methodId?: string
}>()

/**
 * Schemas describe their own references (a link, and what it points to), and content descriptors say where they
 * are defined; every other group is resolved here.
 */
const resolution = computed(() =>
  props.group === 'schemas' || props.group === 'contentDescriptors'
    ? undefined
    : resolveValue(props.document, props.item.value),
)

const descriptor = computed(() =>
  props.group === 'contentDescriptors'
    ? resolveValue<OpenRpcContentDescriptor>(props.document, props.item.value)
    : undefined,
)

const value = computed<Record<string, unknown> | undefined>(() =>
  resolution.value?.ok ? resolution.value.value : undefined,
)

const refersTo = computed(() =>
  resolution.value?.ok && isReference(props.item.value)
    ? resolution.value.ref
    : undefined,
)

const schema = computed(() =>
  props.group === 'schemas'
    ? describeSchema(props.document, props.item.value, props.documentId)
    : undefined,
)

const text = (key: string): string | undefined => {
  const field = value.value?.[key]
  return typeof field === 'string' && field ? field : undefined
}

const description = computed(() => renderMarkdown(text('description')))

const examples = computed(() =>
  resolveList<OpenRpcExample>(props.document, value.value?.params),
)

const pairingResult = computed(() =>
  value.value?.result === undefined
    ? undefined
    : resolveValue<OpenRpcExample>(props.document, value.value.result),
)

const isPairing = computed(
  () =>
    props.group === 'examplePairings' ||
    props.group === 'examplePairingObjects',
)

const KNOWN = [
  'schemas',
  'contentDescriptors',
  'methods',
  'errors',
  'examples',
  'examplePairings',
  'examplePairingObjects',
  'links',
  'tags',
]
</script>

<template>
  <div class="bo-component-body">
    <h4 class="bo-component-title">
      <code>{{ item.name }}</code>
    </h4>

    <OpenRpcSchema
      v-if="schema"
      :node="schema" />

    <OpenRpcMethodDescriptor
      v-else-if="descriptor"
      :descriptor="descriptor"
      :document="document"
      :document-id="documentId"
      param />

    <OpenRpcRef
      v-else-if="resolution && !resolution.ok"
      :reason="resolution.reason"
      :reference="resolution.ref" />

    <template v-else-if="value">
      <p
        v-if="refersTo"
        class="bo-muted bo-defined-at">
        Same as{{ ' '
        }}<OpenRpcRef
          :anchor="refAnchor(refersTo, documentId)"
          :reference="refersTo" />
      </p>

      <div
        v-if="group === 'errors'"
        class="bo-error-heading">
        <code class="bo-error-code">{{ value.code }}</code>{{ ' '
        }}<span>{{ value.message }}</span>
      </div>
      <div
        v-else-if="group === 'methods' || group === 'links' || group === 'tags'"
        class="bo-link-heading">
        <span
          v-if="text('name')"
          class="bo-link-name"
          >{{ text('name') }}</span>{{ ' '
        }}<span
          v-if="group === 'methods' && methodId"
          class="bo-muted"
          >listed as{{ ' '
          }}<OpenRpcRef
            :anchor="methodId"
            :label="text('name') ?? item.name"
            :reference="methodId" /></span
        >{{ ' '
        }}<span
          v-if="group === 'links' && text('method')"
          class="bo-muted"
          >calls <code>{{ text('method') }}</code></span
        >
      </div>
      <div
        v-else-if="group === 'examples' || isPairing"
        class="bo-example-heading">
        <span
          v-if="text('name')"
          class="bo-example-name"
          >{{ text('name') }}</span
        >
      </div>

      <p
        v-if="text('summary')"
        class="bo-muted">
        {{ text('summary') }}
      </p>
      <div
        v-if="description"
        class="bo-markdown markdown"
        v-html="description" />

      <div
        v-if="group === 'errors' && value.data !== undefined"
        class="bo-error-data">
        <span class="bo-label">Data</span>
        <pre class="bo-code"><code>{{ formatJson(value.data) }}</code></pre>
      </div>

      <template v-if="group === 'examples'">
        <a
          v-if="value.value === undefined && text('externalValue')"
          :href="text('externalValue')"
          rel="noopener noreferrer"
          target="_blank"
          >{{ text('externalValue') }}</a
        >
        <pre
          v-else
          class="bo-code"><code>{{ formatJson(value.value) }}</code></pre>
      </template>

      <div
        v-if="isPairing"
        class="bo-example-pair">
        <div class="bo-example-side">
          <div class="bo-label">Params</div>
          <p
            v-if="!examples.length"
            class="bo-muted">
            None
          </p>
          <ul
            v-else
            class="bo-component-examples">
            <li
              v-for="(example, index) in examples"
              :key="index">
              <OpenRpcRef
                v-if="!example.ok"
                :reason="example.reason"
                :reference="example.ref" />
              <template v-else>
                <code>{{ example.value.name ?? `#${index + 1}` }}</code>{{ ' '
                }}<OpenRpcRef
                  v-if="example.ref"
                  :anchor="refAnchor(example.ref, documentId)"
                  :reference="example.ref" />
                <a
                  v-if="
                    example.value.value === undefined &&
                    example.value.externalValue
                  "
                  :href="example.value.externalValue"
                  rel="noopener noreferrer"
                  target="_blank"
                  >{{ example.value.externalValue }}</a
                >
                <pre
                  v-else
                  class="bo-code bo-code-inline"><code>{{ formatJson(example.value.value) }}</code></pre>
              </template>
            </li>
          </ul>
        </div>
        <div class="bo-example-side">
          <div class="bo-label">Result</div>
          <p
            v-if="!pairingResult"
            class="bo-muted">
            None
          </p>
          <OpenRpcRef
            v-else-if="!pairingResult.ok"
            :reason="pairingResult.reason"
            :reference="pairingResult.ref" />
          <template v-else>
            <OpenRpcRef
              v-if="pairingResult.ref"
              :anchor="refAnchor(pairingResult.ref, documentId)"
              :reference="pairingResult.ref" />
            <a
              v-if="
                pairingResult.value.value === undefined &&
                pairingResult.value.externalValue
              "
              :href="pairingResult.value.externalValue"
              rel="noopener noreferrer"
              target="_blank"
              >{{ pairingResult.value.externalValue }}</a
            >
            <pre
              v-else
              class="bo-code"><code>{{ formatJson(pairingResult.value.value) }}</code></pre>
          </template>
        </div>
      </div>

      <template v-if="group === 'links'">
        <p
          v-if="
            value.server &&
            typeof value.server === 'object' &&
            'url' in value.server
          "
          class="bo-muted">
          at <code>{{ (value.server as { url?: string }).url }}</code>
        </p>
        <pre
          v-if="value.params !== undefined"
          class="bo-code"><code>{{ formatJson(value.params) }}</code></pre>
      </template>

      <pre
        v-if="!KNOWN.includes(group)"
        class="bo-code"><code>{{ formatJson(value) }}</code></pre>

      <OpenRpcMethodExtensions :of="value" />
    </template>
  </div>
</template>
