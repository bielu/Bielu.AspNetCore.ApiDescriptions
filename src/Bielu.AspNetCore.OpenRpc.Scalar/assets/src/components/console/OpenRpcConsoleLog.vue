<script setup lang="ts">
import type { ConsoleLogEntry } from '../../helpers/jsonrpc-log'

/** The console's log, newest first, with a button that clears it. */
defineProps<{ entries: ConsoleLogEntry[] }>()
defineEmits<{ clear: [] }>()
</script>

<template>
  <div class="bo-console-log mt-4">
    <div class="mb-1.5 flex items-center justify-between">
      <span class="bielu-caption">Log</span>
      <button
        class="cursor-pointer border-0 bg-transparent p-0 text-xxs text-blue disabled:cursor-not-allowed disabled:opacity-50"
        :disabled="!entries.length"
        type="button"
        @click="$emit('clear')">
        Clear
      </button>
    </div>
    <ul class="bielu-log">
      <li
        v-for="(entry, index) in entries"
        :key="index"
        class="bo-console-log-entry flex gap-2 py-0.5"
        :data-dir="entry.dir">
        <span class="shrink-0 opacity-55">{{ entry.time }}</span>
        <span
          class="shrink-0 self-start rounded px-1 text-3xs uppercase"
          :class="
            entry.dir === 'in'
              ? 'bg-blue/20'
              : entry.dir === 'out'
                ? 'bg-orange/20'
                : 'bg-b-2'
          "
          >{{ entry.dir }}</span
        >
        <span class="min-w-0 wrap-anywhere whitespace-pre-wrap">{{
          entry.text
        }}</span>
      </li>
      <li
        v-if="!entries.length"
        class="text-c-3">
        No messages yet.
      </li>
    </ul>
  </div>
</template>
