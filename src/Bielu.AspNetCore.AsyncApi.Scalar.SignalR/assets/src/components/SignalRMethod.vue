<script setup lang="ts">
import { ScalarButton } from '@scalar/components/button'
import { ScalarTextArea } from '@scalar/components/text-area'
import { cva } from '@scalar/use-hooks/useBindCx'

import type { SignalROperationModel } from '../types'

/** One hub method: what it is, its arguments, and the answer to the last call. */
defineProps<{
  method: SignalROperationModel
  hubUrl: string
  busy: boolean
  result?: { ok: boolean; text: string }
}>()
defineEmits<{ reset: []; send: [] }>()
const args = defineModel<string>('args')

const methodTag = cva({
  base: 'bielu-tag',
  variants: {
    send: { true: 'bg-orange/16 text-orange', false: 'bg-blue/16 text-blue' },
  },
})
const resultBlock = cva({
  base: 'bielu-result mt-2.5',
  variants: { ok: { true: 'border-l-green', false: 'border-l-red' } },
})
</script>

<template>
  <div>
    <div class="flex items-center gap-2.5">
      <span :class="methodTag({ send: method.callType === 'send' })">{{
        (method.callType ?? 'invoke').toUpperCase()
      }}</span>
      <span class="font-code font-medium">{{ method.target }}</span>
      <span class="text-xxs text-c-3">client → server</span>
    </div>
    <p
      v-if="method.summary"
      class="mt-1.5 mb-0 text-c-3">
      {{ method.summary }}
    </p>

    <div class="mt-2.5 flex items-center justify-between">
      <span class="text-xxs text-c-3">Arguments (JSON array)</span>
      <button
        type="button"
        class="cursor-pointer border-0 bg-transparent p-0 text-xxs text-blue disabled:cursor-not-allowed disabled:opacity-50"
        :disabled="method.messages.length === 0"
        @click="$emit('reset')">
        ↺ Reset to example
      </button>
    </div>
    <ScalarTextArea
      v-model="args"
      class="mt-2.5 p-2.5 font-code text-sm"
      rows="6"
      spellcheck="false"
      placeholder='Arguments as a JSON array, e.g. ["alice", "hello"]' />
    <div class="mt-2.5 flex items-center justify-between gap-3">
      <span class="min-w-0 text-xxs wrap-anywhere text-c-3">{{ hubUrl }}</span>
      <ScalarButton
        size="sm"
        :disabled="busy"
        @click="$emit('send')">
        {{ busy ? 'Sending…' : 'Test Request' }}
      </ScalarButton>
    </div>
    <pre
      v-if="result"
      :class="resultBlock({ ok: result.ok })"
      >{{ result.text }}</pre>
  </div>
</template>
