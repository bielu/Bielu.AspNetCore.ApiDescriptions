import type { ArazzoStep } from '@bielu/scalar-arazzo/types'

/**
 * The extension on a step whose message others exchange: the runner waits to see it, rather than sending it itself or
 * taking it from the step that receives it.
 */
export const OBSERVE_EXTENSION = 'x-observe'

export const isObserved = (step: ArazzoStep): boolean => (step as Record<string, unknown>)[OBSERVE_EXTENSION] === true
