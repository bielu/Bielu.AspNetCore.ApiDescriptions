import { resolveLocalRef } from '@bielu/scalar-arazzo/helpers/extensions'
import type { ArazzoDocument, ArazzoStep, ArazzoWorkflow } from '@bielu/scalar-arazzo/types'
import type { InputsSchema } from './fields'

/**
 * The extension on a step that has the runner ask for inputs of the workflow once the step has succeeded:
 * `{ "message": "…", "inputs": ["decision"] }`. Arazzo has no step for a person. As ordinary inputs, the answers are
 * read as `$inputs.decision`, and a runner that doesn't know the extension takes them before the run.
 */
export const ASK_EXTENSION = 'x-ask'

/** What a step asks: a text, with expressions in it, and the names of the inputs to fill in. */
export type Ask = { message?: string; inputs: string[] }

/** A question put to the reader while a run waits. */
export type Question = {
  /** The step it follows (`StepRun.path`). */
  path: string
  message?: string
  /** The schema of just the inputs asked for. */
  schema: InputsSchema
  /** The document that schema is in, for its references. */
  document: ArazzoDocument
  /**
   * The defaults of the inputs of a workflow about to start, which are filled in, as are examples of the others. Not
   * there for a decision, which nobody should make by accident.
   */
  suggest?: Record<string, unknown>
}

export const askOf = (step: ArazzoStep, extension = ASK_EXTENSION): Ask | undefined => {
  const value = (step as Record<string, unknown>)[extension] as Partial<Ask> | undefined
  const inputs = Array.isArray(value?.inputs) ? value.inputs.filter((name) => typeof name === 'string') : []
  return inputs.length ? { message: typeof value!.message === 'string' ? value!.message : undefined, inputs } : undefined
}

/** The inputs a workflow's steps ask for during the run, rather than before it. */
export const askedInputs = (workflow: ArazzoWorkflow | undefined, extension?: string): Set<string> =>
  new Set((workflow?.steps ?? []).flatMap((step) => askOf(step, extension)?.inputs ?? []))

export const inputsSchema = (document: ArazzoDocument | undefined, workflow: ArazzoWorkflow | undefined): InputsSchema | undefined =>
  resolveLocalRef(document, workflow?.inputs) as InputsSchema | undefined

/** A schema with only the inputs `keep` accepts. */
export const pickInputs = (schema: InputsSchema, keep: (name: string) => boolean): InputsSchema => ({
  ...schema,
  properties: Object.fromEntries(Object.entries(schema.properties ?? {}).filter(([name]) => keep(name))),
  required: schema.required?.filter(keep),
})
