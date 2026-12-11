<script setup lang="ts">
import { ref } from 'vue'

import type { ResolvedMethod } from '../../helpers/resolve'
import OpenRpcConsole from './OpenRpcConsole.vue'

/**
 * A method's "Try it" control: a button that opens the console under the method. The console only mounts once
 * opened, and stays mounted while open, so its log and last response survive scrolling past it.
 */
defineProps<{
  document?: unknown
  /** The method, resolved by the method view. */
  method: ResolvedMethod
}>()

const open = ref(false)
</script>

<template>
  <div class="bo-try-it mt-3">
    <button
      :aria-expanded="open"
      class="bo-try-it-toggle cursor-pointer rounded border border-border bg-b-1 px-2.5 py-1 text-xs font-medium text-c-1 hover:bg-b-2"
      type="button"
      @click="open = !open">
      {{ open ? 'Close console' : 'Try it' }}
    </button>
    <OpenRpcConsole
      v-if="open"
      :document="document"
      :method="method" />
  </div>
</template>
