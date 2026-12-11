<script setup lang="ts">
import { ScalarTextInput } from '@scalar/components/text-input'
import { computed } from 'vue'

import { serverVariables } from '../../helpers/jsonrpc-request'
import type { OpenRpcServer } from '../../helpers/resolve'

/**
 * Picks the server to call: a server of the method (or document), its variables (starting at their defaults),
 * and the URL they make, which stays editable for a server running somewhere the document does not say.
 */
const props = defineProps<{ servers: OpenRpcServer[] }>()

const serverIndex = defineModel<number>('serverIndex', { required: true })
const variables = defineModel<Record<string, string>>('variables', {
  required: true,
})
const url = defineModel<string>('url', { required: true })

const server = computed(() => props.servers[serverIndex.value])

const variableEntries = computed(() =>
  Object.entries(serverVariables(server.value)),
)

const setVariable = (name: string, value: string) => {
  variables.value = { ...variables.value, [name]: value }
}
</script>

<template>
  <div class="bo-console-server flex flex-wrap items-end gap-3">
    <label
      v-if="servers.length > 1"
      class="flex flex-col gap-1">
      <span class="bielu-caption">Server</span>
      <select
        v-model.number="serverIndex"
        class="bo-console-server-select bielu-select">
        <option
          v-for="(entry, index) in servers"
          :key="index"
          :value="index">
          {{ entry.name || entry.url }}
        </option>
      </select>
    </label>
    <label
      v-for="[name, variable] in variableEntries"
      :key="name"
      class="flex flex-col gap-1"
      :title="variable.description">
      <span class="bielu-caption">{{ name }}</span>
      <select
        v-if="variable.enum?.length"
        class="bo-console-variable bielu-select"
        :value="variables[name]"
        @change="setVariable(name, ($event.target as HTMLSelectElement).value)">
        <option
          v-for="option in variable.enum"
          :key="option"
          :value="option">
          {{ option }}
        </option>
      </select>
      <ScalarTextInput
        v-else
        class="bo-console-variable px-2 py-1.5"
        :modelValue="variables[name]"
        spellcheck="false"
        @update:modelValue="setVariable(name, String($event))" />
    </label>
    <label class="flex min-w-48 flex-1 flex-col gap-1">
      <span class="bielu-caption">URL</span>
      <ScalarTextInput
        v-model="url"
        class="bo-console-url px-2 py-1.5 font-code"
        spellcheck="false" />
    </label>
  </div>
</template>
