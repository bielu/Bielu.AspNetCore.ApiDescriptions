<script setup lang="ts">
import { cva } from '@scalar/use-hooks/useBindCx'

import type { LogEntry } from '../types'

defineProps<{ entries: LogEntry[] }>()

const logBadge = cva({
  base: 'self-center rounded px-1 text-3xs uppercase',
  variants: { dir: { in: 'bg-blue/20', out: 'bg-orange/20', sys: 'bg-b-2' } },
})
</script>

<template>
  <ul class="bielu-log">
    <li
      v-for="(entry, index) in entries"
      :key="index"
      class="flex gap-2 py-0.5">
      <span class="opacity-55">{{ entry.time }}</span>
      <span :class="logBadge({ dir: entry.dir })">{{ entry.dir }}</span>
      <span>{{ entry.text }}</span>
    </li>
    <li
      v-if="entries.length === 0"
      class="text-c-3">
      No messages yet.
    </li>
  </ul>
</template>
