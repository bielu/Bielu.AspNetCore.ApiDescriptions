<script setup lang="ts">
import { computed } from 'vue'

import { extensionsOf, formatInline } from '../helpers/format'

/**
 * The `x-*` Specification Extensions of one OpenRPC object, folded away by default as the Arazzo view does: they
 * matter to the tools that read them, rarely to someone learning the API. Renders nothing when there are none.
 */
const props = defineProps<{ of: unknown }>()

const entries = computed(() => extensionsOf(props.of))
</script>

<template>
  <details
    v-if="entries.length"
    class="bo-extensions">
    <summary>Extensions ({{ entries.length }})</summary>
    <dl class="bo-key-values">
      <template
        v-for="[name, value] in entries"
        :key="name">
        <dt>
          <code>{{ name }}</code>
        </dt>
        <dd>
          <code>{{ formatInline(value) }}</code>
        </dd>
      </template>
    </dl>
  </details>
</template>
