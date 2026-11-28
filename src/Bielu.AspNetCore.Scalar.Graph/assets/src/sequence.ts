/**
 * A sequence diagram as laid out, ready to draw: what both plugins' sequence views produce before rendering. Arazzo
 * computes it from a workflow's steps (`helpers/sequence-layout.ts`); LikeC4 maps it from the `sequenceLayout` its
 * export holds (`helpers/sequence.ts`). Each draws it its own way (lane heads, arrowheads, label fitting), so only the
 * model is shared: every position in it is final, in the diagram's own coordinates.
 */
import type { Point } from './geometry'

/** A rectangle, by its top-left corner. */
export type Box = { x: number; y: number; width: number; height: number }

/** A participant: its box at the top, and its lifeline down to the bottom of the diagram. */
export type SequenceLane = {
  id: string
  box: Box
  lifeline: { x: number; top: number; bottom: number }
}

/** A message between two lanes, or from a lane back to itself (`self`, drawn as a loop out to the right). */
export type SequenceMessage = {
  id: string
  /** The arrow's route, from its start to its arrowhead. */
  points: Point[]
  self: boolean
  /** Where its label goes, and how the text is anchored there. */
  label: { x: number; y: number; anchor: 'start' | 'middle' }
}

/**
 * A frame around lanes or messages: a combined fragment (`par`, `alt`), a group of steps, or a group of lanes.
 * `depth` is how deeply it is nested, outermost 0; `separators` are the dashed lines between its parts, each with
 * the condition of the part under it.
 */
export type SequenceFrame = Box & {
  id: string
  kind: string
  depth?: number
  separators?: { y: number; guard?: string }[]
}

/** The whole diagram: its extent, the lanes, the activation bars on them, the messages and the frames. */
export type SequenceLayout<
  TMessage extends SequenceMessage = SequenceMessage,
  TFrame extends SequenceFrame = SequenceFrame,
> = {
  bounds: Box
  lanes: SequenceLane[]
  activations: Box[]
  messages: TMessage[]
  frames: TFrame[]
}
