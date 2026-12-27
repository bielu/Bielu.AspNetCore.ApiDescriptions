<script setup lang="ts">
import { onErrorCaptured } from 'vue'

import type { ActionViewComponent } from '../helpers/plugin-actions'

/**
 * Renders what plugins contribute to a slot with what they are about, as Scalar's own `RenderPluginActions`
 * (scalar/scalar#11558) does for AsyncAPI operations and channels.
 */
defineProps<{
  actions: ActionViewComponent[]
  /** What the slot is about: `document`, `documents`, `options`, ...; an action's own `props` win. */
  context: Record<string, unknown>
}>()

// A plugin's view that fails to render must not take the workflow with it.
onErrorCaptured((error) => {
  console.error('[bielu-arazzo] A plugin view failed to render.', error)
  return false
})
</script>

<template>
  <template
    v-for="(action, index) in actions"
    :key="index">
    <component
      :is="action.renderer"
      v-if="action.renderer"
      v-bind="{ ...context, ...action.props, component: action.component }" />
    <component
      :is="action.component"
      v-else
      v-bind="{ ...context, ...action.props }" />
  </template>
</template>
