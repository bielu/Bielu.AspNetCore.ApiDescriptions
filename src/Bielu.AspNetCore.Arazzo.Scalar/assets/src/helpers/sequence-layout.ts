import { type SequenceFrame, type SequenceLayout, type SequenceMessage as LaidOutMessage, truncate } from '@bielu/scalar-graph'

import type { Sequence, SequenceMessage, SequenceStage } from './sequence'

/**
 * Lays out a workflow's sequence diagram (`buildSequence`): where each lane, message and frame goes. The result is
 * @bielu/scalar-graph's `SequenceLayout`, so it can be tested without mounting the view, which only draws it.
 */

/** The column on the left holding each step's name. */
export const GUTTER = 120
/** How wide each lane is. */
export const LANE = 210
/** The lanes' heads, above the first message. */
export const HEADER = 44
/** A message's row. */
const ROW = 36
/** The extra height of a message with a note under its label. */
export const NOTE = 16
/** A stage's title row, above its first message. */
const BAND = 26
/** A `par` fragment's tag row, above its first message. */
const PAR_HEAD = 20
/** How far a frame inside another is inset from it, on each side. */
const INSET = 8
/** How far a lane's call to itself loops out to the right. */
export const SELF = 28
/** Roughly how wide a self-call's text is drawn: 11px code for the label, 10px sans for the note. */
const LABEL_CHAR = 6.7
const NOTE_CHAR = 5.6

/** A message as laid out: the shared model, with its row and whether it opens its step (its first message). */
export type SequenceRow = LaidOutMessage & {
  message: SequenceMessage
  /** The row's baseline. */
  y: number
  /** The first message of its step, which carries the step's name in the gutter. */
  first: boolean
  /** The centres of the lanes it goes from and to. */
  x1: number
  x2: number
}

/**
 * A frame as laid out: a stage's band, or a `par` or `alt` fragment. A stage carries its number in run order, an
 * `alt` its first operand's condition beside its tag.
 */
export type SequenceFragment = SequenceFrame & {
  kind: 'stage' | 'par' | 'alt'
  depth: number
  separators: { y: number; guard?: string }[]
  stage?: SequenceStage
  number?: number
  guard?: string
}

export type ArazzoSequenceLayout = SequenceLayout<SequenceRow, SequenceFragment>

/**
 * A frame a message is drawn in: a stage's band, or a `par` or `alt` fragment; `branch` is the part it is in
 * (a `par`'s branch, an `alt`'s operand), and `guard` the operand's condition.
 */
type Frame = {
  key: string
  kind: 'stage' | 'par' | 'alt'
  branch: string
  stage?: SequenceStage
  guard?: string
}

/** Whether two messages are of one step: the same id, in the same stage (a stage's step ids are its workflow's). */
const sameStep = (a: SequenceMessage, b: SequenceMessage | undefined) => !!b && a.stepId === b.stepId && a.stage === b.stage

/**
 * The frames a message is in, outermost first: the `par` its top-level step is a branch of, the stage it is in,
 * the `par` its step is a branch of inside that stage, and the `alt` of the ways its step can end.
 */
const framesOf = (sequence: Sequence, message: SequenceMessage): Frame[] => {
  const { stages, parallels } = sequence
  const own = message.stage ?? message.stepId
  const frames: Frame[] = []
  const outer = parallels.find((parallel) => !parallel.scope && parallel.steps.includes(own))
  if (outer) {
    frames.push({ key: `par:${outer.id}`, kind: 'par', branch: own })
  }
  const stage = message.stage ? stages.find((candidate) => candidate.id === message.stage) : undefined
  if (stage) {
    frames.push({ key: `stage:${stage.id}`, kind: 'stage', branch: stage.id, stage })
  }
  const inner = message.stage
    ? parallels.find((parallel) => parallel.scope === message.stage && parallel.steps.includes(message.stepId))
    : undefined
  if (inner) {
    frames.push({ key: `par:${inner.id}`, kind: 'par', branch: message.stepId })
  }
  // Innermost: the ways the message's step can end.
  if (message.operand) {
    frames.push({
      key: `alt:${message.operand.alt}`,
      kind: 'alt',
      branch: String(message.operand.index),
      guard: message.operand.guard,
    })
  }
  return frames
}

/** A frame while its rows are laid out: where it starts and ends, before its width is known. */
type OpenFragment = Omit<SequenceFragment, 'x' | 'y' | 'width' | 'height'> & { top: number; bottom: number }

/**
 * Lays out a sequence: a lane per participant, and each message on its own row, the first message of a step
 * carrying the step's name. Each frame spans the rows of its messages: a stage has a title row, numbered in run
 * order, a `par` a row for its tag, with a dashed line between its branches, and an `alt` a dashed line between its
 * operands, each under its condition. Frames inside frames are inset, so every edge shows.
 */
export const layoutSequence = (sequence: Sequence): ArazzoSequenceLayout => {
  const laneX = new Map(sequence.participants.map((participant, index) => [participant.id, GUTTER + index * LANE + LANE / 2]))
  const { messages } = sequence
  const fragments: OpenFragment[] = []
  const open: { fragment: OpenFragment; branch: string }[] = []
  let stageNumber = 0
  let y = HEADER + 24
  let lastBottom = y
  /** Closes the innermost open frames down to `depth`, each a little below the one inside it. */
  const close = (depth: number) => {
    let below = 12
    while (open.length > depth) {
      open.pop()!.fragment.bottom = lastBottom + below
      below += 8
      y += 8
    }
  }
  const rows: SequenceRow[] = messages.map((message, index) => {
    const previous = messages[index - 1]
    const next = messages[index + 1]
    const frames = framesOf(sequence, message)
    let kept = 0
    while (kept < open.length && kept < frames.length && open[kept]!.fragment.id === frames[kept]!.key) {
      kept++
    }
    close(kept)
    for (let depth = 0; depth < kept; depth++) {
      const entry = open[depth]!
      if (entry.branch !== frames[depth]!.branch) {
        // A new branch of a `par` or operand of an `alt`: a dashed line across it, with the operand's condition.
        entry.branch = frames[depth]!.branch
        const guard = frames[depth]!.guard
        y += guard ? 18 : 10
        entry.fragment.separators.push({ y: y - (guard ? 39 : 31), ...(guard ? { guard } : {}) })
      }
    }
    for (let depth = kept; depth < frames.length; depth++) {
      const frame = frames[depth]!
      const fragment: OpenFragment = {
        id: frame.key,
        kind: frame.kind,
        ...(frame.stage ? { stage: frame.stage, number: ++stageNumber } : {}),
        ...(frame.guard ? { guard: frame.guard } : {}),
        top: y - 18,
        bottom: 0,
        depth,
        separators: [],
      }
      fragments.push(fragment)
      open.push({ fragment, branch: frame.branch })
      y += frame.kind === 'stage' ? BAND : PAR_HEAD
    }
    const x1 = laneX.get(message.from) ?? GUTTER
    const x2 = laneX.get(message.to) ?? GUTTER
    const self = x1 === x2
    const row: SequenceRow = {
      id: String(index),
      message,
      y,
      first: !sameStep(message, previous),
      x1,
      x2,
      self,
      // A lane calling itself loops out to the right and back; any other message runs between its lanes' edges.
      points: self
        ? [
            { x: x1 + 4, y: y - 7 },
            { x: x1 + 4 + SELF, y: y - 7 },
            { x: x1 + 4 + SELF, y: y + 7 },
            { x: x1 + 8, y: y + 7 },
          ]
        : [
            { x: x1 + (x2 > x1 ? 4 : -4), y },
            { x: x2 + (x2 > x1 ? -4 : 4), y },
          ],
      label: self ? { x: x1 + SELF + 10, y: y + 4, anchor: 'start' } : { x: (x1 + x2) / 2, y: y - 6, anchor: 'middle' },
    }
    lastBottom = y + (message.note ? NOTE : 0)
    y += ROW + (message.note ? NOTE : 0) + (next && !sameStep(message, next) ? 8 : 0)
    return row
  })
  close(0)

  // Wide enough for every lane, and for the text beside a lane's call to itself, which starts right of its loop and
  // so can run past the rightmost lane's edge.
  const width = Math.max(
    GUTTER + sequence.participants.length * LANE,
    ...rows
      .filter((row) => row.self)
      .map(
        (row) =>
          row.x1 +
          SELF +
          10 +
          Math.max(
            truncate(row.message.label, 36).length * LABEL_CHAR,
            row.message.note ? truncate(row.message.note, 60).length * NOTE_CHAR : 0,
          ) +
          12,
      ),
  )
  const last = rows[rows.length - 1]
  const height = Math.max(
    last ? last.y + (last.message.note ? NOTE : 0) + 24 : HEADER + 24,
    ...fragments.map((fragment) => fragment.bottom + 12),
  )

  return {
    bounds: { x: 0, y: 0, width, height },
    lanes: sequence.participants.map((participant) => {
      const x = laneX.get(participant.id)!
      return {
        id: participant.id,
        box: { x: x - (LANE - 24) / 2, y: 4, width: LANE - 24, height: HEADER - 10 },
        lifeline: { x, top: HEADER, bottom: height - 8 },
      }
    }),
    activations: [],
    messages: rows,
    // Outermost first, so a frame inside another is drawn over it; each inset by how deep it is nested.
    frames: [...fragments]
      .sort((a, b) => a.depth - b.depth)
      .map(({ top, bottom, ...fragment }) => {
        const inset = 4 + fragment.depth * INSET
        return { ...fragment, x: inset, y: top, width: width - 2 * inset, height: bottom - top }
      }),
  }
}
