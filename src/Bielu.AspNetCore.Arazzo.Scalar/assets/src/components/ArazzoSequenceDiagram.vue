<script setup lang="ts">
import { truncate } from '@bielu/scalar-graph'
import { computed, nextTick, useId } from 'vue'
import { goToAnchor } from '../helpers/navigation'
import {
  CLIENT_ID,
  type Sequence,
  type SequenceMessage,
} from '../helpers/sequence'
import { layoutSequence, SELF } from '../helpers/sequence-layout'

/**
 * The workflow as a sequence diagram: a lane for the client and one per service or broker it talks to, and the
 * steps' requests, responses and messages top to bottom in the order they run. Each step's name on the left
 * opens the step, by pointer, Enter or Space alike, and emits `navigate` first so a full-window view can close.
 *
 * The diagram shrinks to its column only down to a readable scale; with more lanes than fit, it scrolls sideways.
 */
const props = defineProps<{
  sequence: Sequence
  /** stepId → the id of that step's section, so a step's name opens it. */
  stepSectionIds: Record<string, string>
  /** Grow to fill the full-window view, rather than fit the column beside the steps. */
  fit?: boolean
}>()

const emit = defineEmits<{
  /** A step's name was activated; the step is being opened. */
  navigate: [stepId: string]
}>()

const MAX_LABEL = 28
/** The smallest the diagram is drawn at (11px labels at about 9px); narrower than that, it scrolls instead. */
const MIN_SCALE = 0.85

const markerId = `ba-seq-${useId()}`

const cut = (text: string, length = MAX_LABEL): string => truncate(text, length)

/** Where every lane, message and frame goes (`helpers/sequence-layout.ts`). */
const layout = computed(() => layoutSequence(props.sequence))

const rows = computed(() => layout.value.messages)
const bands = computed(() =>
  layout.value.frames.filter((frame) => frame.kind === 'stage'),
)
/** The `par` and `alt` fragments. */
const combined = computed(() =>
  layout.value.frames.filter((frame) => frame.kind !== 'stage'),
)
const width = computed(() => layout.value.bounds.width)
const height = computed(() => layout.value.bounds.height)

/**
 * The section a step's name opens. A stage's steps are listed inside the step that invokes their workflow, so
 * theirs is that step's section (their own ids can repeat this workflow's).
 */
const sectionOf = (message: SequenceMessage): string | undefined =>
  props.stepSectionIds[message.stage ?? message.stepId]

/** A response or a delivered message is drawn dashed, as in UML: what comes back, rather than what is sent. */
const dashed = (message: SequenceMessage): boolean =>
  message.kind === 'response'

const open = (event: Event, stepId: string, section: string | undefined) => {
  if (section) {
    const from = event.currentTarget as Element
    emit('navigate', stepId)
    void goToAnchor(from, { anchor: section, stepSection: section }, nextTick, {
      focus: true,
    })
  }
}

const onKeydown = (
  event: KeyboardEvent,
  stepId: string,
  section: string | undefined,
) => {
  if (event.key === 'Enter' || event.key === ' ') {
    event.preventDefault()
    open(event, stepId, section)
  }
}

const isClient = (id: string) => id === CLIENT_ID
</script>

<template>
  <div
    class="ba-sequence"
    :class="{ 'ba-sequence-fit': fit }">
    <svg
      :aria-label="`Sequence of ${sequence.messages.length} messages between ${sequence.participants.map((participant) => participant.label).join(', ')}`"
      role="group"
      :style="{
        minWidth: `${width * MIN_SCALE}px`,
        maxWidth: `${width * (fit ? 1.4 : 1)}px`,
      }"
      :viewBox="`0 0 ${width} ${height}`"
      width="100%">
      <defs>
        <marker
          :id="markerId"
          markerHeight="8"
          markerWidth="8"
          orient="auto-start-reverse"
          refX="8"
          refY="4"
          viewBox="0 0 8 8">
          <path
            class="ba-sequence-arrow"
            d="M0,0 L8,4 L0,8 z" />
        </marker>
      </defs>

      <!-- Behind the lifelines and messages: each stage's band, titled with its workflow. -->
      <g
        v-for="band in bands"
        :key="band.id"
        class="ba-sequence-stage">
        <title>
          {{ band.number }} · {{ band.stage!.label }} (workflow
          {{ band.stage!.workflowId }}){{
            band.stage!.note ? ` — ${band.stage!.note}` : ''
          }}
        </title>
        <rect
          :height="band.height"
          rx="6"
          :width="band.width"
          :x="band.x"
          :y="band.y" />
        <g
          :aria-label="`Go to step ${band.stage!.id}`"
          class="ba-sequence-stage-title"
          :class="{ 'ba-diagram-link': !!stepSectionIds[band.stage!.id] }"
          role="link"
          tabindex="0"
          @click="open($event, band.stage!.id, stepSectionIds[band.stage!.id])"
          @keydown="
            onKeydown($event, band.stage!.id, stepSectionIds[band.stage!.id])
          ">
          <text
            dominant-baseline="central"
            :x="band.x + 8"
            :y="band.y + 13">
            {{ band.number }} · {{ cut(band.stage!.label, 60) }}
          </text>
        </g>
        <text
          v-if="band.stage!.note"
          class="ba-sequence-note"
          dominant-baseline="central"
          text-anchor="end"
          :x="band.x + band.width - 10"
          :y="band.y + 13">
          {{ cut(band.stage!.note, 60) }}
        </text>
      </g>

      <!--
        UML combined fragments: a `par` frames steps that run at the same time, its branches divided by dashed
        lines; an `alt` frames the ways a step can end, each operand under its condition.
      -->
      <g
        v-for="fragment in combined"
        :key="fragment.id"
        class="ba-sequence-fragment"
        :class="`ba-sequence-${fragment.kind}`">
        <title>
          {{
            fragment.kind === 'par'
              ? 'Run at the same time'
              : 'The ways the step can end'
          }}
        </title>
        <rect
          :height="fragment.height"
          rx="4"
          :width="fragment.width"
          :x="fragment.x"
          :y="fragment.y" />
        <path
          class="ba-sequence-fragment-tag"
          :d="`M${fragment.x},${fragment.y} h30 v10 l-6,6 h-24 z`" />
        <text
          class="ba-sequence-fragment-label"
          dominant-baseline="central"
          :x="fragment.x + 5"
          :y="fragment.y + 8">
          {{ fragment.kind }}
        </text>
        <text
          v-if="fragment.guard"
          class="ba-sequence-guard"
          dominant-baseline="central"
          :x="fragment.x + 36"
          :y="fragment.y + 8">
          [{{ cut(fragment.guard, 60) }}]
          <title v-if="fragment.guard.length > 60">{{ fragment.guard }}</title>
        </text>
        <g
          v-for="separator in fragment.separators"
          :key="separator.y">
          <line
            class="ba-sequence-fragment-separator"
            :x1="fragment.x"
            :x2="fragment.x + fragment.width"
            :y1="separator.y"
            :y2="separator.y" />
          <text
            v-if="separator.guard"
            class="ba-sequence-guard"
            dominant-baseline="central"
            :x="fragment.x + 6"
            :y="separator.y + 9">
            [{{ cut(separator.guard, 60) }}]
            <title v-if="separator.guard.length > 60">
              {{ separator.guard }}
            </title>
          </text>
        </g>
      </g>

      <g
        v-for="(participant, index) in sequence.participants"
        :key="participant.id"
        class="ba-sequence-participant"
        :class="{ 'ba-sequence-client': isClient(participant.id) }">
        <title>
          {{
            [participant.label, participant.detail, participant.description]
              .filter(Boolean)
              .join(' — ')
          }}
        </title>
        <line
          class="ba-sequence-lifeline"
          :x1="layout.lanes[index]!.lifeline.x"
          :x2="layout.lanes[index]!.lifeline.x"
          :y1="layout.lanes[index]!.lifeline.top"
          :y2="layout.lanes[index]!.lifeline.bottom" />
        <rect
          :height="layout.lanes[index]!.box.height"
          rx="6"
          :width="layout.lanes[index]!.box.width"
          :x="layout.lanes[index]!.box.x"
          :y="layout.lanes[index]!.box.y" />
        <rect
          v-if="participant.spec"
          :class="`ba-diagram-spec ba-spec-${participant.spec}`"
          :height="layout.lanes[index]!.box.height - 2"
          rx="5"
          width="6"
          :x="layout.lanes[index]!.box.x + 1"
          :y="layout.lanes[index]!.box.y + 1" />
        <text
          dominant-baseline="central"
          text-anchor="middle"
          :x="layout.lanes[index]!.lifeline.x"
          :y="
            participant.detail
              ? 14
              : layout.lanes[index]!.box.y + layout.lanes[index]!.box.height / 2
          ">
          {{ cut(participant.label, 24) }}
        </text>
        <text
          v-if="participant.detail"
          class="ba-sequence-detail"
          dominant-baseline="central"
          text-anchor="middle"
          :x="layout.lanes[index]!.lifeline.x"
          y="29">
          {{ cut(participant.detail, 30) }}
        </text>
      </g>

      <g
        v-for="(row, index) in rows"
        :key="index"
        class="ba-sequence-message"
        :class="`ba-sequence-${row.message.kind}`">
        <g
          v-if="row.first"
          :aria-label="`Go to step ${row.message.stepId}`"
          class="ba-sequence-step"
          :class="{ 'ba-diagram-link': !!sectionOf(row.message) }"
          role="link"
          tabindex="0"
          @click="open($event, row.message.stepId, sectionOf(row.message))"
          @keydown="
            onKeydown($event, row.message.stepId, sectionOf(row.message))
          ">
          <title>Go to step {{ row.message.stepId }}</title>
          <text
            dominant-baseline="central"
            x="8"
            :y="row.y">
            {{ cut(row.message.stepId, 16) }}
          </text>
        </g>
        <title>
          {{ row.message.label
          }}{{ row.message.note ? ` — ${row.message.note}` : '' }}
        </title>
        <!-- A lane calling itself (an actor that is also the step's target): a loop out to the right and back. -->
        <path
          v-if="row.self"
          class="ba-sequence-line ba-sequence-self"
          :class="{ 'ba-sequence-dashed': dashed(row.message) }"
          :d="`M${row.x1 + 4},${row.y - 7} h${SELF} v14 h-${SELF - 4}`"
          fill="none"
          :marker-end="`url(#${markerId})`" />
        <line
          v-else
          class="ba-sequence-line"
          :class="{ 'ba-sequence-dashed': dashed(row.message) }"
          :marker-end="`url(#${markerId})`"
          :x1="row.points[0]!.x"
          :x2="row.points[1]!.x"
          :y1="row.y"
          :y2="row.y" />
        <text
          class="ba-sequence-label"
          :text-anchor="row.label.anchor"
          :x="row.label.x"
          :y="row.label.y">
          {{ cut(row.message.label, 36) }}
        </text>
        <text
          v-if="row.message.note"
          class="ba-sequence-note"
          :text-anchor="row.label.anchor"
          :x="row.label.x"
          :y="row.y + (row.self ? 17 : 13)">
          {{ cut(row.message.note, 60) }}
        </text>
      </g>
    </svg>
  </div>
</template>
