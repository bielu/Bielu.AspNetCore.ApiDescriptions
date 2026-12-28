<script setup lang="ts">
import { ScalarButton } from '@scalar/components/button'
import { ScalarTextArea } from '@scalar/components/text-area'
import { computed, ref } from 'vue'

import type { Question } from './ask'
import { fieldsOf, inputsOf } from './fields'
import InputTable from './InputTable.vue'

/**
 * What a run waits for the reader to say. Only the inputs of a workflow that runs first come with `values`: a decision
 * is never chosen beforehand, so nobody approves by accident.
 */
const props = defineProps<{
  question: Question & { values?: Record<string, unknown> }
}>()
const emit = defineEmits<{ answer: [inputs: Record<string, unknown>] }>()

/** Without a form for them, the inputs are edited as JSON. */
const form = computed(() => fieldsOf(props.question.schema))
const fields = computed(() => form.value ?? [])
const json = ref(JSON.stringify(props.question.values ?? {}, null, 2))
const problem = ref<string>()

const answerJson = () => {
  let inputs: unknown
  try {
    inputs = JSON.parse(json.value)
  } catch (error) {
    problem.value = `The inputs are not valid JSON: ${(error as Error).message}`
    return
  }
  if (!inputs || typeof inputs !== 'object' || Array.isArray(inputs)) {
    problem.value = 'The inputs have to be a JSON object'
    return
  }
  const given = inputs as Record<string, unknown>
  const missing = (props.question.schema.required ?? []).filter(
    (name) => given[name] === undefined,
  )
  if (missing.length) {
    problem.value = `Fill in ${missing.join(', ')} first`
    return
  }
  emit('answer', given)
}
/** The one choice to make, when there is one: a button per value, which also sends the rest. */
const choice = computed(() => {
  const choices = fields.value.filter((field) => field.options)
  return choices.length === 1 ? choices[0] : undefined
})
const others = computed(() =>
  fields.value.filter((field) => field !== choice.value),
)

const values = ref<Record<string, unknown>>({ ...props.question.values })
const omitted = ref<Record<string, boolean>>({})
const incomplete = computed(() =>
  others.value
    .filter(
      (field) =>
        field.required &&
        ['', undefined, null].includes(values.value[field.name] as string),
    )
    .map((field) => field.name),
)

const answer = (chosen: Record<string, unknown> = {}) => {
  if (incomplete.value.length) {
    return
  }
  // An optional one nothing was typed in is left out.
  const given = Object.fromEntries(
    Object.entries({ ...values.value, ...chosen }).filter(
      ([, value]) => value !== '',
    ),
  )
  emit(
    'answer',
    inputsOf(
      fields.value.filter((field) => field.name in given),
      given,
      omitted.value,
    ),
  )
}

const labelOf = (option: string) =>
  option.charAt(0).toUpperCase() + option.slice(1)
</script>

<template>
  <div
    aria-label="The run waits for your answer"
    class="bar-question mt-2 ml-7.5 overflow-hidden rounded border border-border bg-b-1"
    role="group">
    <p
      v-if="question.message"
      class="bar-question-message m-0 px-3 py-2.5 text-sm whitespace-pre-line text-c-1">
      {{ question.message }}
    </p>
    <InputTable
      v-if="others.length"
      v-model:omitted="omitted"
      v-model:values="values"
      :fields="others"
      @submit="!choice && answer()" />
    <ScalarTextArea
      v-if="!form"
      v-model="json"
      aria-label="Inputs"
      class="rounded-none border-t p-3 font-code text-xs shadow-none"
      rows="8"
      spellcheck="false" />
    <p
      v-if="problem"
      class="bar-question-error m-0 px-3 pt-2 text-sm text-red"
      role="alert">
      {{ problem }}
    </p>
    <div class="flex flex-wrap items-center gap-2 border-t px-3 py-2.5">
      <template v-if="choice">
        <ScalarButton
          v-for="option in choice.options"
          :key="option"
          class="bar-choice"
          :data-choice="option"
          :disabled="incomplete.length > 0"
          size="sm"
          variant="outlined"
          @click="answer({ [choice.name]: option })"
          >{{ labelOf(option) }}</ScalarButton
        >
      </template>
      <ScalarButton
        v-else
        class="bar-answer"
        :disabled="incomplete.length > 0"
        size="sm"
        @click="form ? answer() : answerJson()"
        >Continue</ScalarButton
      >
      <span
        v-if="incomplete.length"
        class="text-xs text-c-3"
        >Fill in {{ incomplete.join(', ') }} first</span
      >
    </div>
  </div>
</template>
