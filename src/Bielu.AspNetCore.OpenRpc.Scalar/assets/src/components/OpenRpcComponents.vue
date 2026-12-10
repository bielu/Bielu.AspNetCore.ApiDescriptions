<script setup lang="ts">
import { computed } from 'vue'

import type { ComponentGroup } from '../helpers/components'
import type { SearchFilter } from '../helpers/search'
import OpenRpcComponent from './OpenRpcComponent.vue'
import OpenRpcMethodExtensions from './OpenRpcMethodExtensions.vue'

/**
 * The components page: each group of the Components Object as a section, each component anchored at
 * `<documentId>/components/<group>/<name>`, the id every reference to it links to. A filter hides the components
 * it does not match, and the groups left with none.
 */
const props = defineProps<{
  document: unknown
  documentId: string
  groups: ComponentGroup[]
  /** What the page's filter leaves; everything when absent. */
  filter?: SearchFilter
  /** The method section each `methods` component is listed as, by component name. */
  methodIds: Record<string, string>
}>()

const shown = (anchor: string) => !props.filter || props.filter.ids.has(anchor)

const visibleGroups = computed(
  () =>
    new Set(
      props.groups
        .filter((group) => group.items.some((item) => shown(item.anchor)))
        .map((group) => group.group),
    ),
)

const extensionsOwner = computed(() => {
  const document = props.document as { components?: unknown } | undefined
  return document?.components
})
</script>

<template>
  <div class="bo-components">
    <section
      v-for="group in groups"
      v-show="visibleGroups.has(group.group)"
      :id="group.anchor"
      :key="group.group"
      class="bo-component-group"
      :data-nav-id="group.anchor">
      <h3 class="bo-subtitle">
        {{ group.title }}{{ ' '
        }}<span class="bo-muted bo-component-count">{{
          group.items.length
        }}</span>
      </h3>
      <ul class="bo-component-list">
        <li
          v-for="item in group.items"
          v-show="shown(item.anchor)"
          :id="item.anchor"
          :key="item.name"
          class="bo-component"
          :data-nav-id="item.anchor">
          <OpenRpcComponent
            :document="document"
            :document-id="documentId"
            :group="group.group"
            :item="item"
            :method-id="
              group.group === 'methods' ? methodIds[item.name] : undefined
            " />
        </li>
      </ul>
    </section>
    <OpenRpcMethodExtensions :of="extensionsOwner" />
  </div>
</template>
