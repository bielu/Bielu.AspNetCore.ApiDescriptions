import type { Point, SequenceFrame, SequenceLane, SequenceLayout, SequenceMessage } from '@bielu/scalar-graph'

import type { LikeC4Box, LikeC4Edge, LikeC4SequenceActor, LikeC4SequenceLayout, LikeC4View } from '../types'
import { stepNumber } from './view-layout'

/** How wide an activation bar (the box on a lifeline where a step starts or ends) is drawn. */
export const ACTIVATION_WIDTH = 10

/** How far right of its lifeline a self-step's loop reaches. */
const LOOP_WIDTH = 44

/** How wide a step's label may grow before it wraps. */
export const STEP_LABEL_WIDTH = 260

/** A step, drawn from one lane's activation bar to another's (or back to its own): a message with its edge. */
export type SequenceStep = SequenceMessage & {
  number: string
  edge: LikeC4Edge
}

/** An element grouping lanes (an element shown with its children), or a `parallel` block of steps. */
export type SequenceDiagramFrame = SequenceFrame & { kind: 'compound' | 'parallel' }

/**
 * What a sequence view is drawn from, as @bielu/scalar-graph's `SequenceLayout`: the lanes, the activation bars, the
 * steps (its messages), and any frames around them.
 */
export type SequenceDiagram = SequenceLayout<SequenceStep, SequenceDiagramFrame>

const isBox = (value: unknown): value is LikeC4Box => {
  const box = value as Partial<LikeC4Box> | undefined
  return [box?.x, box?.y, box?.width, box?.height].every((part) => typeof part === 'number' && Number.isFinite(part))
}

/**
 * The box everything drawn covers: the lanes, the activation bars, the frames, the steps' routes, and their
 * labels, each as wide as it may grow (`STEP_LABEL_WIDTH`): out to the right of a loop's, and to both sides
 * of an arrow's centred one. A short label widens the box more than it needs, but none is clipped.
 */
const drawnExtent = (
  actors: readonly LikeC4SequenceActor[],
  activations: readonly LikeC4Box[],
  frames: readonly LikeC4Box[],
  steps: readonly SequenceStep[],
): LikeC4Box => {
  const boxes = [...actors, ...activations, ...frames]
  const labelSpan = (step: SequenceStep): number[] =>
    step.label.anchor === 'start'
      ? [step.label.x, step.label.x + STEP_LABEL_WIDTH]
      : [step.label.x - STEP_LABEL_WIDTH / 2, step.label.x + STEP_LABEL_WIDTH / 2]
  const xs = [
    ...boxes.flatMap((box) => [box.x, box.x + box.width]),
    ...steps.flatMap((step) => [...step.points.map((point) => point.x), ...labelSpan(step)]),
  ]
  const ys = [...boxes.flatMap((box) => [box.y, box.y + box.height]), ...steps.flatMap((step) => step.points.map((point) => point.y))]
  const left = Math.min(...xs)
  const top = Math.min(...ys)
  return { x: left, y: top, width: Math.max(...xs) - left, height: Math.max(...ys) - top }
}

/**
 * Turns LikeC4's sequence layout into what the view draws. LikeC4 places each lane and, on it, a port for each
 * step's end (`cx`/`cy`, relative to the lane's box); a step goes from its source port to its target port.
 * Steps whose ports are missing are left out, so a layout from another LikeC4 version draws what it can.
 */
export const sequenceDiagram = (view: LikeC4View): SequenceDiagram | undefined => {
  const layout: LikeC4SequenceLayout | undefined = view.sequenceLayout
  const actors = (layout?.actors ?? []).filter((actor) => isBox(actor) && typeof actor.id === 'string')
  if (!layout || actors.length === 0) {
    return undefined
  }
  const ports = new Map<string, { x: number; y: number; height: number; lane: string }>()
  const activations: LikeC4Box[] = []
  for (const actor of actors) {
    for (const port of actor.ports ?? []) {
      const x = actor.x + port.cx
      const y = actor.y + port.cy
      const height = port.height ?? 24
      ports.set(port.id, { x, y, height, lane: actor.id })
      activations.push({ x: x - ACTIVATION_WIDTH / 2, y: y - height / 2, width: ACTIVATION_WIDTH, height })
    }
  }
  const edges = new Map((view.edges ?? []).map((edge) => [edge.id, edge]))
  const steps: SequenceStep[] = []
  ;(layout.steps ?? []).forEach((step, index) => {
    const source = ports.get(step.sourceHandle)
    const target = ports.get(step.targetHandle)
    const edge = edges.get(step.id)
    if (!source || !target || !edge) {
      return
    }
    const number = stepNumber(step.id) ?? String(index + 1)
    const half = ACTIVATION_WIDTH / 2
    if (source.lane === target.lane) {
      const out = source.x + half
      const loop = out + LOOP_WIDTH
      steps.push({
        id: step.id,
        number,
        edge,
        self: true,
        points: [
          { x: out, y: source.y },
          { x: loop, y: source.y },
          { x: loop, y: target.y },
          { x: out, y: target.y },
        ],
        label: { x: loop + 8, y: (source.y + target.y) / 2 + 4, anchor: 'start' },
      })
      return
    }
    const direction = target.x > source.x ? 1 : -1
    const from: Point = { x: source.x + half * direction, y: source.y }
    const to: Point = { x: target.x - half * direction, y: target.y }
    steps.push({
      id: step.id,
      number,
      edge,
      self: false,
      points: [from, to],
      label: { x: (from.x + to.x) / 2, y: Math.min(from.y, to.y) - 8, anchor: 'middle' },
    })
  })
  const frames: SequenceDiagramFrame[] = [
    ...(layout.compounds ?? [])
      .filter((compound): compound is LikeC4Box & { id: string; origin?: string; depth?: number } => isBox(compound))
      .sort((a, b) => (a.depth ?? 0) - (b.depth ?? 0))
      .map((compound) => ({ ...compound, id: compound.origin ?? compound.id, kind: 'compound' as const })),
    ...(layout.parallelAreas ?? [])
      .filter((area): area is LikeC4Box & { parallelPrefix?: string } => isBox(area))
      .map((area, index) => ({ ...area, id: area.parallelPrefix ?? `parallel-${index}`, kind: 'parallel' as const })),
  ]
  // The sequence's own extent, else the view's, else what is drawn, so lifelines always run downwards.
  const bounds = isBox(layout.bounds)
    ? layout.bounds
    : isBox(view.bounds)
      ? view.bounds
      : drawnExtent(actors, activations, frames, steps)
  const bottom = bounds.y + bounds.height
  const lanes: SequenceLane[] = actors.map((actor) => ({
    id: actor.id,
    box: { x: actor.x, y: actor.y, width: actor.width, height: actor.height },
    lifeline: { x: actor.x + actor.width / 2, top: actor.y + actor.height, bottom },
  }))
  return { bounds, lanes, activations, messages: steps, frames }
}
