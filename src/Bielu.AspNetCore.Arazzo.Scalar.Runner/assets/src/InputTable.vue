<script setup lang="ts">
import {
  DataTable,
  DataTableCell,
  DataTableCheckbox,
  DataTableInput,
  DataTableRow,
} from '@scalar/api-client/components/data-table'

import type { Field } from './fields'

/** A row per input, as Scalar's Test Request has one per parameter. */
defineProps<{ fields: Field[] }>()

/** What the fields hold. The table's inputs only know text: `inputsOf` makes numbers and booleans of it. */
const values = defineModel<Record<string, unknown>>('values', {
  required: true,
})
/** The optional inputs to leave out. */
const omitted = defineModel<Record<string, boolean>>('omitted', {
  required: true,
})
const emit = defineEmits<{
  /** Enter was pressed in a field. */
  submit: []
}>()

const setValue = (field: Field, value: string | number) => {
  values.value = { ...values.value, [field.name]: value }
  omitted.value = { ...omitted.value, [field.name]: false }
}

const submitOnEnter = (event: KeyboardEvent) => {
  // Enter also picks a suggestion of an input method.
  if (!event.isComposing) {
    emit('submit')
  }
}

/** No variables: an input is sent as it is typed. */
const environment = { color: '', variables: [] }
</script>

<template>
  <DataTable :columns="['32px', 'minmax(96px, 2fr)', '3fr']">
    <DataTableRow
      v-for="field in fields"
      :key="field.name">
      <DataTableCheckbox
        :ariaLabel="`Include ${field.name}`"
        class="!border-r"
        :disabled="field.required"
        :modelValue="!omitted[field.name]"
        @update:modelValue="omitted = { ...omitted, [field.name]: !$event }" />
      <DataTableCell :title="field.description">
        <span
          class="min-w-0 self-center truncate px-2"
          :class="omitted[field.name] ? 'text-c-3' : 'text-c-1'"
          >{{ field.name }}</span
        >
      </DataTableCell>
      <DataTableInput
        :aria-label="field.name"
        :canAddCustomEnumValue="false"
        :data-input="field.name"
        :enum="field.options"
        :environment="environment"
        :modelValue="String(values[field.name] ?? '')"
        :required="field.required"
        :type="field.type === 'password' ? 'password' : 'text'"
        :withFakeData="false"
        v-bind="field.type === 'password' ? {} : { withVariables: false }"
        @keydown.enter="submitOnEnter"
        @update:modelValue="setValue(field, $event)" />
    </DataTableRow>
  </DataTable>
</template>
