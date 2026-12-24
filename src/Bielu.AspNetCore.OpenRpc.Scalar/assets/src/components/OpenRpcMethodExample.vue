<script setup lang="ts">
import { renderMarkdown } from '@bielu/scalar-core/markdown'
import { computed, ref } from 'vue'

import { formatJson } from '../helpers/format'
import { buildJsonRpcRequest, exampleRequestParams } from '../helpers/request'
import type { ResolvedExamplePairing, ResolvedMethod } from '../helpers/resolve'
import OpenRpcMethodExtensions from './OpenRpcMethodExtensions.vue'
import OpenRpcRef from './OpenRpcRef.vue'

/**
 * One Example Pairing: its params and result side by side, then the JSON-RPC request body those params make,
 * shaped by the method's `paramStructure`, with a copy button. An example param that could not be resolved, or
 * whose value is only at an `externalValue` URL, is shown and named as left out of the request, and so is one
 * that would fill a param another example param already fills.
 */
const props = defineProps<{
  pairing: ResolvedExamplePairing
  method: ResolvedMethod
}>()

const description = computed(() => renderMarkdown(props.pairing.description))

const call = computed(() =>
  exampleRequestParams(props.method.params, props.pairing.params),
)

/**
 * A notification's request carries no id: a method without a result is one (OpenRPC 1.3+), and so is a pairing
 * without a result, which the spec defines as showing the method used as a notification.
 */
const notification = computed(
  () => props.method.result === undefined || props.pairing.result === undefined,
)

const request = computed(() =>
  formatJson(
    buildJsonRpcRequest(
      props.method.name,
      call.value.params,
      props.method.paramStructure,
      notification.value ? null : 1,
    ),
  ),
)

const leftOut = computed(() => [
  ...call.value.unresolved,
  ...call.value.external,
])

const copyStatus = ref('')
const copyRequest = async () => {
  try {
    await navigator.clipboard.writeText(request.value)
    copyStatus.value = 'Copied'
  } catch {
    copyStatus.value = 'Select the text to copy it'
  }
  setTimeout(() => (copyStatus.value = ''), 2000)
}
</script>

<template>
  <div class="bo-example">
    <div class="bo-example-heading">
      <span class="bo-example-name">{{ pairing.name ?? 'Example' }}</span>{{
        ' '
      }}<span
        v-if="pairing.summary"
        class="bo-muted"
        >{{ pairing.summary }}</span
      >
    </div>
    <div
      v-if="description"
      class="bo-markdown markdown"
      v-html="description" />

    <div class="bo-example-pair">
      <div class="bo-example-side">
        <div class="bo-label">Params</div>
        <p
          v-if="!pairing.params.length"
          class="bo-muted">
          None
        </p>
        <dl
          v-else
          class="bo-key-values">
          <template
            v-for="(param, index) in pairing.params"
            :key="index">
            <template v-if="param.ok">
              <dt>
                <code>{{ param.value.name ?? `#${index + 1}` }}</code>
              </dt>
              <dd>
                <a
                  v-if="
                    param.value.value === undefined && param.value.externalValue
                  "
                  :href="param.value.externalValue"
                  rel="noopener noreferrer"
                  target="_blank"
                  >{{ param.value.externalValue }}</a
                >
                <pre
                  v-else
                  class="bo-code bo-code-inline"><code>{{ formatJson(param.value.value) }}</code></pre>
              </dd>
            </template>
            <template v-else>
              <dt>
                <code>#{{ index + 1 }}</code>
              </dt>
              <dd>
                <OpenRpcRef
                  :reason="param.reason"
                  :reference="param.ref" />
              </dd>
            </template>
          </template>
        </dl>
      </div>
      <div class="bo-example-side">
        <div class="bo-label">Result</div>
        <p
          v-if="!pairing.result"
          class="bo-muted">
          None
        </p>
        <OpenRpcRef
          v-else-if="!pairing.result.ok"
          :reason="pairing.result.reason"
          :reference="pairing.result.ref" />
        <a
          v-else-if="
            pairing.result.value.value === undefined &&
            pairing.result.value.externalValue
          "
          :href="pairing.result.value.externalValue"
          rel="noopener noreferrer"
          target="_blank"
          >{{ pairing.result.value.externalValue }}</a
        >
        <pre
          v-else
          class="bo-code"><code>{{ formatJson(pairing.result.value.value) }}</code></pre>
      </div>
    </div>

    <div class="bo-request">
      <div class="bo-request-heading">
        <span class="bo-label">JSON-RPC request</span>
        <button
          class="bo-button"
          type="button"
          @click="copyRequest">
          Copy
        </button>
        <span
          aria-live="polite"
          class="bo-muted"
          >{{ copyStatus }}</span
        >
      </div>
      <p
        v-if="leftOut.length"
        class="bo-muted bo-request-note">
        Left out of the request, since the view cannot read their values:
        {{ leftOut.join(', ') }}
      </p>
      <p
        v-if="call.conflicts.length"
        class="bo-muted bo-request-note bo-request-conflicts">
        Left out of the request, since another example param already fills the
        same param or has the same name: {{ call.conflicts.join(', ') }}
      </p>
      <pre class="bo-code"><code>{{ request }}</code></pre>
    </div>
    <OpenRpcMethodExtensions :of="pairing.source" />
  </div>
</template>
