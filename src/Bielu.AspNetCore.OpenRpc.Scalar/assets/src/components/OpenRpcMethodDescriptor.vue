<script setup lang="ts">
import { renderMarkdown } from '@bielu/scalar-core/markdown'
import { Badge as ScalarBadge } from '@scalar/blocks/shared'
import { computed } from 'vue'

import { componentAnchor } from '../helpers/format'
import {
  componentOf,
  type OpenRpcContentDescriptor,
  type Resolution,
} from '../helpers/resolve'
import { describeSchema } from '../helpers/schema'
import OpenRpcMethodExtensions from './OpenRpcMethodExtensions.vue'
import OpenRpcRef from './OpenRpcRef.vue'
import OpenRpcSchema from './OpenRpcSchema.vue'

/**
 * A Content Descriptor: one of a method's params, or its result. Its name, whether it is required (params only:
 * `required` defaults to `false`), its summary and description, and its schema. One reached through a reference
 * says where it is defined; one whose reference could not be followed is the unresolved marker.
 */
const props = defineProps<{
  descriptor: Resolution<OpenRpcContentDescriptor>
  document: unknown
  documentId?: string
  /** Shows the required/optional flag (for params; a result has none). */
  param?: boolean
}>()

const value = computed(() =>
  props.descriptor.ok ? props.descriptor.value : undefined,
)

const definedAt = computed(() => {
  const ref = props.descriptor.ok ? props.descriptor.ref : undefined
  if (!ref) {
    return undefined
  }
  const component = componentOf(ref)
  return {
    ref,
    anchor:
      component && props.documentId
        ? componentAnchor(props.documentId, component.group, component.name)
        : undefined,
  }
})

const schema = computed(() =>
  value.value && value.value.schema !== undefined
    ? describeSchema(props.document, value.value.schema, props.documentId)
    : undefined,
)

const description = computed(() => renderMarkdown(value.value?.description))
</script>

<template>
  <div class="bo-descriptor">
    <OpenRpcRef
      v-if="!descriptor.ok"
      :reason="descriptor.reason"
      :reference="descriptor.ref" />
    <template v-else-if="value">
      <div class="bo-descriptor-heading">
        <code class="bo-descriptor-name">{{
          value.name ?? '(unnamed)'
        }}</code>{{ ' '
        }}<span
          v-if="param && value.required"
          class="bo-required"
          >required</span
        ><span
          v-else-if="param"
          class="bo-optional"
          >optional</span
        >{{ ' '
        }}<ScalarBadge
          v-if="value.deprecated"
          class="bo-badge"
          color="var(--scalar-color-orange)"
          >deprecated</ScalarBadge
        >{{ ' '
        }}<span
          v-if="definedAt"
          class="bo-muted bo-defined-at"
          >from
          <OpenRpcRef
            :anchor="definedAt.anchor"
            :reference="definedAt.ref"
        /></span>
      </div>
      <p
        v-if="value.summary"
        class="bo-muted bo-descriptor-summary">
        {{ value.summary }}
      </p>
      <div
        v-if="description"
        class="bo-markdown markdown bo-descriptor-description"
        v-html="description" />
      <OpenRpcSchema
        v-if="schema"
        :node="schema" />
      <OpenRpcMethodExtensions :of="value" />
    </template>
  </div>
</template>
