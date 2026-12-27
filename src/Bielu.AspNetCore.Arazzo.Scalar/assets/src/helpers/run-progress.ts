/** How far a step of a run is. */
export type StepStatus = 'pending' | 'running' | 'waiting' | 'succeeded' | 'failed' | 'skipped'

/**
 * Bubbles from a runner's element (`@bielu/scalar-arazzo-runner`) whenever a step of its run changes, so the view around it can show the progress
 * too (the Arazzo view colours the workflow overview). Nothing depends on anyone listening.
 */
export const RUN_PROGRESS_EVENT = 'arazzo:run-progress'

/** The status of each step of the workflow being run, by step id; empty when the run is cleared. */
export type RunProgress = { workflowId: string; steps: Record<string, StepStatus> }

export const runProgressEvent = (detail: RunProgress): CustomEvent<RunProgress> => new CustomEvent(RUN_PROGRESS_EVENT, { bubbles: true, detail })
