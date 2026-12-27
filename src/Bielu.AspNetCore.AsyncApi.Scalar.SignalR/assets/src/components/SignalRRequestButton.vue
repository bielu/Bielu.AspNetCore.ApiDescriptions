<script setup lang="ts">
import { operationKeyOf } from '@bielu/scalar-core'
import { ScalarButton } from '@scalar/components/button'
import { computed } from 'vue'

import { callableOperations, openRequest } from '../requests'

const props = defineProps<{
  /** The operation's navigation entry, from Scalar's `asyncapi.operation.actions` view. */
  entry?: { id?: string }
}>()

const key = computed(() => operationKeyOf(props.entry?.id))
</script>

<template>
  <ScalarButton
    v-if="key && openRequest && callableOperations.has(key)"
    size="sm"
    @click="openRequest(key)">
    Test Request
  </ScalarButton>
</template>
