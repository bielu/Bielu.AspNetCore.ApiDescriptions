<script setup lang="ts">
import { renderMarkdown } from '@bielu/scalar-core/markdown'
import { Badge as ScalarBadge } from '@scalar/blocks/shared'
import { computed } from 'vue'

import {
  combinatorLabel,
  showsTarget,
  type SchemaNode,
} from '../helpers/schema'
import OpenRpcRef from './OpenRpcRef.vue'

/**
 * One JSON Schema, described (see `describeSchema`): a line with its name (for a property), type, reference and
 * details, its description, then what is inside it: properties, array items, `oneOf`/`anyOf`/`allOf` options,
 * and for a reference the schema it points to. A nested schema's inside folds away; a reference's always does,
 * since the components page shows it too. A schema cut off because the whole one is too large to describe says so.
 */
const props = defineProps<{
  node: SchemaNode
  /** The property's name, when the schema is an object's property. */
  name?: string
  required?: boolean
  /** Folds the inside of the schema into a "Show …" toggle. */
  fold?: boolean
}>()

/** A reference's own type is usually unset: it reads as the type of what it points to. */
const type = computed(() => props.node.type ?? props.node.target?.type)

const description = computed(() => renderMarkdown(props.node.description))

const inside = computed(
  () =>
    props.node.properties.length > 0 ||
    !!props.node.items ||
    props.node.combinators.length > 0,
)

const foldLabel = computed(() => {
  const count = props.node.properties.length
  return count
    ? `Show ${count} ${count === 1 ? 'property' : 'properties'}`
    : props.node.items
      ? 'Show items'
      : 'Show options'
})
</script>

<template>
  <div class="bo-schema">
    <div class="bo-schema-heading">
      <code
        v-if="name"
        class="bo-schema-name"
        >{{ name }}</code>{{ ' '
      }}<span
        v-if="type"
        class="bo-schema-type"
        >{{ type }}</span
      >{{ ' '
      }}<OpenRpcRef
        v-if="node.reference"
        :anchor="node.reference.anchor"
        :label="node.reference.name"
        :reason="node.reference.unresolved"
        :reference="node.reference.ref" />{{ ' '
      }}<span
        v-if="node.title"
        class="bo-schema-detail"
        >{{ node.title }}</span
      >{{ ' '
      }}<span
        v-for="detail in node.details"
        :key="detail"
        class="bo-schema-detail"
        >{{ detail }}{{ ' ' }}</span
      ><span
        v-if="required"
        class="bo-required"
        >required</span
      >{{ ' '
      }}<ScalarBadge
        v-if="node.deprecated"
        class="bo-badge"
        >deprecated</ScalarBadge
      >{{ ' '
      }}<span
        v-if="node.truncated"
        class="bo-muted bo-schema-truncated"
        >not described further: the schema is too large to show in full</span
      >
    </div>
    <div
      v-if="description"
      class="bo-markdown markdown bo-schema-description"
      v-html="description" />

    <details
      v-if="node.target && showsTarget(node.target)"
      class="bo-schema-children">
      <summary>Show {{ node.reference?.name ?? 'schema' }}</summary>
      <OpenRpcSchema :node="node.target" />
    </details>

    <component
      :is="fold ? 'details' : 'div'"
      v-if="inside"
      class="bo-schema-children">
      <summary v-if="fold">{{ foldLabel }}</summary>
      <ul
        v-if="node.properties.length"
        class="bo-schema-properties">
        <li
          v-for="property in node.properties"
          :key="property.name">
          <OpenRpcSchema
            fold
            :name="property.name"
            :node="property.node"
            :required="property.required" />
        </li>
      </ul>
      <div
        v-if="node.items"
        class="bo-schema-items">
        <span class="bo-schema-label">Items</span>
        <OpenRpcSchema
          fold
          :node="node.items" />
      </div>
      <div
        v-for="combinator in node.combinators"
        :key="combinator.keyword"
        class="bo-schema-combinator">
        <span class="bo-schema-label">{{
          combinatorLabel(combinator.keyword)
        }}</span>
        <ol class="bo-schema-options">
          <li
            v-for="(option, index) in combinator.options"
            :key="index">
            <OpenRpcSchema
              fold
              :node="option" />
          </li>
        </ol>
      </div>
    </component>
  </div>
</template>
