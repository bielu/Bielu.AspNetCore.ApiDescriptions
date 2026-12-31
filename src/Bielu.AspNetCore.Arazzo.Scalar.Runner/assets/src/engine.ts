import { jsonpath } from 'json-p3'
import { effectiveFailureActions, effectiveSuccessActions } from '@bielu/scalar-arazzo/helpers/actions'
import { resolveLocalRef } from '@bielu/scalar-arazzo/helpers/extensions'
import { runOrder } from '@bielu/scalar-arazzo/helpers/execution-order'
import { parseJsonPointer, resolveStepTarget, resolveWorkflow, type ChannelTarget, type StepTarget } from '@bielu/scalar-arazzo/helpers/resolve-target'
import { resolveReusables } from '@bielu/scalar-arazzo/helpers/reusable'
import { targetDisplayName } from '@bielu/scalar-arazzo/helpers/target-link'
import type { ArazzoDocument, ArazzoFailureAction, ArazzoParameter, ArazzoRequestBody, ArazzoStep, ArazzoSuccessAction, ArazzoWorkflow } from '@bielu/scalar-arazzo/types'
import { askedInputs, askOf, type Ask, type Question, inputsSchema, pickInputs } from './ask'
import { asText, checkCriterion, evaluateExpression, fillIn, own, typeName, type CriterionResult, type Exchange, type RunScope } from './evaluate'
import { isObserved } from './observe'
import { addressOf, callsClient, type ChannelTransport, contentTypeOf, type HttpTransport, isHub, missingParameters, type ParameterValue, withParameters } from './transports'
import { untilStopped } from './until-stopped'
import { replaceXPath } from './xpath'

import type { StepStatus } from '@bielu/scalar-arazzo/helpers/run-progress'

export type { StepStatus }

/** One step of a run, updated in place as it goes: what the progress view shows. */
export type StepRun = {
  /** The step ids leading here (`checkout/payment/authorize`), unique in the run. */
  path: string
  workflowId: string
  stepId: string
  /** 0 for the workflow that was started, 1 for a workflow one of its steps invokes, and so on. */
  depth: number
  kind: StepTarget['kind'] | undefined
  /** What it does: `POST /orders`, `receive orderPlaced`, a workflow's id. */
  label: string
  status: StepStatus
  /** What it is doing or waiting for, while it runs. */
  activity?: string
  attempt: number
  startedAt?: number
  durationMs?: number
  exchange?: Exchange
  criteria: CriterionResult[]
  outputs?: Record<string, unknown>
  /** Expressions that had no value where the step used them. */
  missing: string[]
  /** The action that ran after it, when one did. */
  action?: string
  error?: string
}

export type RunResult = { status: 'succeeded' | 'failed' | 'stopped'; outputs: Record<string, unknown>; error?: string }

/** How a workflow ended, with its inputs as they were by then: a step may have asked the reader for some. */
type Invocation = RunResult & { inputs: Record<string, unknown> }

export type RunOptions = {
  document: ArazzoDocument
  /** The workspace documents the steps' targets are in. */
  documents: Record<string, unknown>
  workflowId: string
  inputs: Record<string, unknown>
  http: HttpTransport
  channels: ChannelTransport
  /** Filled with a record per step before the first one runs. Pass a reactive array to show progress. */
  steps: StepRun[]
  signal: AbortSignal
  /** Puts a step's question (`x-ask`) to the reader, and resolves to the inputs they give. */
  ask?: (question: Question) => Promise<Record<string, unknown>>
  /** Told what each workflow is started with, before its first step, whoever gave it those inputs. */
  started?: (document: ArazzoDocument, workflow: ArazzoWorkflow, inputs: Record<string, unknown>) => void
  /** The extension steps ask with, when it isn't `x-ask`. */
  askExtension?: string
}

/** How long the first step waits for the channels to open. One that takes longer only holds up the step receiving from it. */
export const OPENING_LIMIT = 5000

/** A loop of `goto`s ends here rather than calling the API forever. */
const MAX_STEPS = 200
/** How long a `receive` step without a `timeout` waits. */
export const DEFAULT_RECEIVE_TIMEOUT = 60_000

type AnyRecord = Record<string, any>

const clone = <T>(value: T): T => (value === undefined ? value : (JSON.parse(JSON.stringify(value)) as T))

const messageOf = (error: unknown): string => (error instanceof Error ? error.message : String(error))

/** The longest delay a timer takes: a longer one would fire at once. */
const MAX_DELAY = 2 ** 31 - 1

/** Waits, unless the run is stopped first. */
const sleep = (milliseconds: number, signal: AbortSignal): Promise<void> =>
  new Promise((resolve, reject) => {
    signal.throwIfAborted()
    const stop = () => {
      clearTimeout(timer)
      reject(signal.reason)
    }
    const timer = setTimeout(() => {
      signal.removeEventListener('abort', stop)
      resolve()
    }, Math.min(milliseconds, MAX_DELAY))
    signal.addEventListener('abort', stop, { once: true })
  })

/** A time limit that can be put on hold. Runs from the start. */
const deadline = (milliseconds: number, passed: () => void) => {
  let left = Math.min(milliseconds, MAX_DELAY)
  let since = 0
  let timer: ReturnType<typeof setTimeout>
  const resume = () => {
    since = Date.now()
    timer = setTimeout(passed, left)
  }
  const pause = () => {
    clearTimeout(timer)
    left = Math.max(0, left - (Date.now() - since))
  }
  resume()
  return { pause, resume }
}

/** The seconds a `Retry-After` header asks to wait (RFC 9110: a number of them, or a date), if it says so. */
const retryAfterOf = (value: unknown): number | undefined => {
  if (typeof value !== 'string' || !value.trim()) {
    return undefined
  }
  const seconds = Number(value)
  if (!Number.isNaN(seconds)) {
    return seconds >= 0 ? seconds : undefined
  }
  const date = Date.parse(value)
  return Number.isNaN(date) ? undefined : Math.max(0, Math.ceil((date - Date.now()) / 1000))
}

/** A JSON payload may be written as text, a template with expressions in it: read it, so it is sent as JSON. */
const parseTemplate = (payload: unknown, contentType: string | undefined): unknown => {
  if (typeof payload !== 'string' || !/^\s*[{[]/.test(payload) || !/json/i.test(contentType ?? 'json')) {
    return payload
  }
  try {
    return JSON.parse(payload)
  } catch {
    return payload
  }
}

/** Whether a step sends or receives. One that only names a hub's operation does the opposite of the hub. */
export const actionOf = (step: ArazzoStep, target: ChannelTarget, root: AnyRecord | undefined): string | undefined => {
  if (step.action || !target.operation || !root || !isHub(target, root)) {
    return step.action ?? target.operation?.action
  }
  return callsClient(root, target.operation) ? 'receive' : 'send'
}

/** Whether the runner listens for a step's message: to receive it, or to see others exchange it. */
const listens = (step: ArazzoStep, target: StepTarget | undefined, root: AnyRecord | undefined): target is ChannelTarget =>
  target?.kind === 'channel' && (isObserved(step) || actionOf(step, target, root) === 'receive')

const labelOf = (step: ArazzoStep, target: StepTarget | undefined, root: AnyRecord | undefined): string => {
  if (target?.kind === 'operation' && target.method && target.path) {
    return `${target.method.toUpperCase()} ${target.path}`
  }
  const name = target ? targetDisplayName(target) || target.identifier : 'no target'
  return target?.kind === 'channel' ? `${isObserved(step) ? 'observe' : (actionOf(step, target, root) ?? 'use')} ${target.channelName ?? name}` : name
}

/** Sets the values a request body's `replacements` name in a copy of its payload. */
const applyReplacements = (payload: unknown, body: ArazzoRequestBody, contentType: string | undefined, scope: RunScope, missing: string[]): unknown => {
  let result = clone(payload)
  for (const replacement of body.replacements ?? []) {
    // A copy: a later replacement may change something inside it.
    const value = clone(fillIn(replacement.value, scope, missing))
    if (value === undefined) {
      continue
    }
    const type = replacement.targetSelectorType ? typeName(replacement.targetSelectorType) : /\bxml\b/i.test(contentType ?? '') ? 'xpath' : replacement.target.startsWith('$') ? 'jsonpath' : 'jsonpointer'
    if (type === 'xpath') {
      result = replaceXPath(replacement.target, result, asText(value))
      if (result === undefined) {
        throw new Error(`The replacement ${replacement.target} matches nothing in the payload`)
      }
      continue
    }
    if (type !== 'jsonpointer' && type !== 'jsonpath') {
      throw new Error(`The runner cannot apply ${type} replacements yet`)
    }
    if (type === 'jsonpointer' && replacement.target && !replacement.target.startsWith('/')) {
      throw new Error(`The replacement ${replacement.target} is not a JSON Pointer`)
    }
    const locations =
      type === 'jsonpointer'
        ? [parseJsonPointer(replacement.target)]
        : [...jsonpath.query(replacement.target, result as never)].map((node) => node.location)
    if (!locations.length) {
      throw new Error(`The replacement ${replacement.target} matches nothing in the payload`)
    }
    for (const location of locations) {
      if (!location.length) {
        result = value
        continue
      }
      const parent = location.slice(0, -1).reduce<unknown>(own, result) as AnyRecord | undefined
      const key = String(location[location.length - 1])
      if (!parent || typeof parent !== 'object' || (Array.isArray(parent) && !/^\d+$/.test(key))) {
        throw new Error(`The replacement ${replacement.target} points outside the payload`)
      }
      ;(parent as AnyRecord)[key] = value
    }
  }
  return result
}

/** The parameters of a step, with those of its workflow. */
export const parametersOf = (document: ArazzoDocument, workflow: ArazzoWorkflow, step: ArazzoStep, target: StepTarget | undefined): ArazzoParameter[] => {
  // A step's parameter replaces its workflow's of the same name and location. For a channel, none means its address, as `path` does.
  const unsaid = target?.kind === 'channel' ? 'path' : ''
  const merged = new Map<string, ArazzoParameter>()
  for (const parameter of [...resolveReusables<ArazzoParameter>(document, workflow.parameters), ...resolveReusables<ArazzoParameter>(document, step.parameters)]) {
    merged.set(`${parameter.in ?? unsaid}:${parameter.name}`, parameter)
  }
  return [...merged.values()]
}

/** Runs a workflow. Never throws: what went wrong is on the step it went wrong in, and in the result. */
export const runWorkflow = async (options: RunOptions): Promise<RunResult> => {
  const { documents, http, channels, steps, signal } = options
  let executed = 0

  const recordsOf = (document: ArazzoDocument, workflow: ArazzoWorkflow, prefix: string, depth: number): StepRun[] =>
    runOrder(workflow.steps ?? [], document).map((step) => {
      const target = resolveStepTarget(document, step, documents)
      return {
        path: `${prefix}${step.stepId}`,
        workflowId: workflow.workflowId,
        stepId: step.stepId,
        depth,
        kind: target?.kind,
        label: labelOf(step, target, rootOf(target)),
        status: 'pending',
        attempt: 0,
        criteria: [],
        missing: [],
      }
    })

  /** Where in the list a workflow's steps go: right below the step invoking it. */
  const below = (record: StepRun) => () => steps.findIndex((candidate) => candidate.path === record.path) + 1

  /** Where the steps of the dependencies that succeeded are listed: they don't run again. */
  const kept = new Set<string>()

  /**
   * Lists a workflow's steps, at the end unless `at` says where, below those of its dependencies that ran already. Read
   * back from the array, which may hand out reactive copies.
   */
  const list = (document: ArazzoDocument, workflow: ArazzoWorkflow, prefix: string, depth: number, at = () => steps.length) => {
    const stale = steps.filter((record) => prefix && record.path.startsWith(prefix))
    stale.forEach((record) => steps.splice(steps.indexOf(record), 1))
    const done = [...kept].filter((path) => path.startsWith(prefix))
    const ran = stale.filter((record) => done.some((path) => record.path.startsWith(path)))
    steps.splice(at(), 0, ...ran, ...recordsOf(document, workflow, prefix, depth))
  }

  /** Every channel the workflow, and the workflows it can reach, may receive from. */
  const receives = (document: ArazzoDocument, workflow: ArazzoWorkflow, seen = new Set<ArazzoWorkflow>()): ChannelTarget[] => {
    if (seen.has(workflow)) {
      return []
    }
    seen.add(workflow)
    const receivesOf = (workflowId: string | undefined) => {
      const next = resolveWorkflow(document, workflowId, documents)
      return next ? receives(next.document, next.workflow, seen) : []
    }
    return (workflow.dependsOn ?? []).flatMap(receivesOf).concat((workflow.steps ?? []).flatMap((step) => {
      const target = resolveStepTarget(document, step, documents)
      const reached = [step.workflowId, ...[...effectiveSuccessActions(document, workflow, step), ...effectiveFailureActions(document, workflow, step)].map((action) => action.workflowId)]
      return [
        ...(listens(step, target, rootOf(target)) ? [target] : []),
        ...reached.flatMap(receivesOf),
      ]
    }))
  }

  /** The workflows that succeeded in this run, and with what, for those that depend on them. */
  const completed = new Map<ArazzoWorkflow, { inputs: Record<string, unknown>; outputs: Record<string, unknown> }>()

  /** What the workflows of the document that reads them gave: theirs is the plain id, also when another document's has the same. */
  const local = new WeakSet<object>()

  /** Lets a workflow read what another one was given and gave, by the id it used and by the plain one. */
  const remember = (scope: RunScope, workflowId: string, next: { document: ArazzoDocument; workflow: ArazzoWorkflow }, { inputs, outputs }: Pick<Invocation, 'inputs' | 'outputs'>) => {
    const result = { inputs, outputs }
    const plain = next.workflow.workflowId
    if (next.document === scope.document) {
      local.add(result)
    }
    scope.workflows[workflowId] = result
    if (local.has(result) || !local.has(scope.workflows[plain] ?? {})) {
      scope.workflows[plain] = result
    }
  }

  /** The workflows being run, each invoked by the one before it. */
  const underway: ArazzoWorkflow[] = []

  /** Every answer the reader gave in this run, in order, with its question: those a step led to are the ones added while it ran. */
  const replies: unknown[] = []

  /** Why the workflows a workflow depends on cannot all run before it, also those they depend on in turn. Found before the first call. */
  const dependencyProblem = (document: ArazzoDocument, workflow: ArazzoWorkflow, waiting: ArazzoWorkflow[] = [...underway, workflow], checked = new Set<ArazzoWorkflow>()): string | undefined => {
    for (const workflowId of workflow.dependsOn ?? []) {
      const needed = resolveWorkflow(document, workflowId, documents)
      if (!needed) {
        return `Workflow ${workflow.workflowId} depends on ${workflowId}, which was not found`
      }
      // Many may depend on the same one: following it each time would take forever.
      if (completed.has(needed.workflow) || checked.has(needed.workflow)) {
        continue
      }
      if (waiting.includes(needed.workflow)) {
        return `Workflow ${workflow.workflowId} depends on ${workflowId}, which cannot finish before it`
      }
      const problem = dependencyProblem(needed.document, needed.workflow, [...waiting, needed.workflow], checked)
      if (problem) {
        return problem
      }
      checked.add(needed.workflow)
    }
    return undefined
  }

  /** The time limits of the steps under way: a step that invokes a workflow, and those that workflow is in turn at. */
  const deadlines = new Set<ReturnType<typeof deadline>>()

  // The tails end with the run, however it ends.
  const listening = new AbortController()
  /** The channels being opened. Only a step that receives from one fails with it, or waits for it: the run may never get there. */
  const opening = new Map<string, Promise<void>>()
  /** Those of them that failed: the step that receives tries once more, as the credentials or the server may be right by then. */
  const failed = new Set<string>()
  /** The messages each step that observes has seen, by its path: like one that receives, it gets another one when it runs again. */
  const seen = new Map<string, Set<unknown>>()
  const rootOf = (target: StepTarget | undefined) => (target?.documentName ? (documents[target.documentName] as AnyRecord | undefined) : undefined)
  // By its address too: with other parameters it is another one. A hub is listened to per operation, each being a method of its own.
  const channelKey = (target: ChannelTarget, root: AnyRecord) =>
    [target.documentName, target.channelName ?? target.identifier, addressOf(target, root), target.operation && isHub(target, root) ? (target.operationName ?? target.identifier) : ''].join('\n')

  /** Starts opening the channels that are not open yet, with `again` also those that failed to, and waits for them, but no longer than `OPENING_LIMIT`. */
  const open = async (targets: ChannelTarget[], until: AbortSignal, again = false): Promise<void> => {
    const started: Promise<void>[] = []
    for (const target of targets) {
      const root = rootOf(target)
      // Without its document, the step says so itself; without its address, it is opened once that is known.
      if (!root || missingParameters(target, root).length) {
        continue
      }
      const key = channelKey(target, root)
      if (!opening.has(key) || (again && failed.delete(key))) {
        const opened = channels.open(target, root, listening.signal)
        opening.set(key, opened)
        opened.catch(() => failed.add(key))
        started.push(opened)
      }
    }
    if (!started.length) {
      return
    }
    let timer: ReturnType<typeof setTimeout> | undefined
    const enough = new Promise<void>((resolve) => (timer = setTimeout(resolve, OPENING_LIMIT)))
    try {
      await untilStopped(Promise.race([Promise.allSettled(started), enough]), until)
    } finally {
      clearTimeout(timer)
    }
  }

  /** What a workflow nobody passes inputs to starts with: their defaults, and the names of the required ones without. */
  const defaultInputs = (document: ArazzoDocument, workflow: ArazzoWorkflow) => {
    const asked = askedInputs(workflow, options.askExtension)
    const all = inputsSchema(document, workflow)
    const schema = all && pickInputs(all, (name) => !asked.has(name))
    const properties = Object.entries(schema?.properties ?? {}).map(([name, value]) => [name, resolveLocalRef(document, value) as AnyRecord | undefined] as const)
    const defaults: Record<string, unknown> = Object.fromEntries(properties.filter(([, value]) => value?.default !== undefined).map(([name, value]) => [name, clone(value!.default)]))
    return { schema, defaults, needed: (schema?.required ?? []).filter((name) => defaults[name] === undefined) }
  }

  /**
   * The channels a workflow's steps receive from whose address depends on values, as far as those are known by now.
   * Opened before the next step, which may be the one that has the message sent. Also those of the workflows it can
   * reach, with the inputs they will get: `within` are the ones leading here, and `visited` the inputs each was looked at with.
   */
  const addressed = (document: ArazzoDocument, workflow: ArazzoWorkflow, scope: RunScope, within: ArazzoWorkflow[] = [], visited = new Map<ArazzoWorkflow, Set<string>>()): ChannelTarget[] => {
    // With what the workflows it depends on gave, where they ran already, as it will have when it starts. What it has read before stays.
    const known: RunScope = { ...scope, workflows: Object.assign(Object.create(null), scope.workflows), exchange: undefined }
    for (const workflowId of workflow.dependsOn ?? []) {
      const needed = resolveWorkflow(document, workflowId, documents)
      const result = needed && completed.get(needed.workflow)
      const read = scope.workflows[workflowId]
      // What is there may be another document's of the same id, which gives way to its own.
      if (result && (!read || (needed.document === document && !local.has(read)))) {
        remember(known, workflowId, needed, result)
      }
    }
    const follow = (workflowId: string | undefined, given: ArazzoParameter[]): ChannelTarget[] => {
      const next = resolveWorkflow(document, workflowId, documents)
      if (!next || next.workflow === workflow || within.includes(next.workflow)) {
        return []
      }
      const inputs = Object.fromEntries(
        given.flatMap((parameter) => {
          const missing: string[] = []
          try {
            const value = fillIn(parameter.value, known, missing)
            return missing.length ? [] : [[parameter.name, value]]
          } catch {
            return []
          }
        }),
      )
      const looked = visited.get(next.workflow) ?? new Set<string>()
      visited.set(next.workflow, looked)
      const key = JSON.stringify(inputs)
      if (looked.has(key)) {
        return []
      }
      looked.add(key)
      return addressed(next.document, next.workflow, { document: next.document, inputs, outputs: {}, steps: Object.create(null), workflows: Object.create(null) }, [...within, workflow], visited)
    }
    const before = (workflow.dependsOn ?? []).flatMap((workflowId) => {
      const needed = resolveWorkflow(document, workflowId, documents)
      if (!needed || completed.has(needed.workflow)) {
        return []
      }
      // When the reader is asked for one, the defaults may be changed as well.
      const start = defaultInputs(needed.document, needed.workflow)
      return follow(workflowId, start.needed.length ? [] : Object.entries(start.defaults).map(([name, value]) => ({ name, value }) as ArazzoParameter))
    })
    const own = (workflow.steps ?? []).flatMap((step) => {
      const reached = [...effectiveSuccessActions(document, workflow, step), ...effectiveFailureActions(document, workflow, step)].flatMap((action) =>
        action.workflowId ? follow(action.workflowId, resolveReusables<ArazzoParameter>(document, action.parameters)) : [],
      )
      const target = resolveStepTarget(document, step, documents)
      if (target?.kind === 'workflow') {
        return [...follow(step.workflowId, parametersOf(document, workflow, step, target)), ...reached]
      }
      const root = rootOf(target)
      if (!root || !listens(step, target, root) || !target.channel?.parameters) {
        return reached
      }
      const needed = missingParameters(target, root)
      const unknown = new Set<string>()
      const values = parametersOf(document, workflow, step, target).map((parameter): ParameterValue => {
        const missing: string[] = []
        let value: unknown
        try {
          value = fillIn(parameter.value, known, missing)
        } catch {
          // The run may never get to the step, which says so itself when it does.
          missing.push(parameter.name)
        }
        if (missing.length && (parameter.in ?? 'path') === 'path') {
          unknown.add(parameter.name)
        }
        return { name: parameter.name, in: parameter.in, value }
      })
      // Not with its default either: the step will have a value.
      return needed.some((name) => unknown.has(name)) ? reached : [withParameters(target, root, values), ...reached]
    })
    return [...before, ...own]
  }

  /** Puts a question to the reader, whose time is nobody's: not of the steps that invoked this workflow either. */
  const put = (question: Question, record: StepRun, until: AbortSignal): Promise<Record<string, unknown>> => {
    Object.assign(record, { status: 'waiting', activity: 'Waiting for your answer' })
    deadlines.forEach((limit) => limit.pause())
    return untilStopped(options.ask!(question), until).finally(() => deadlines.forEach((limit) => limit.resume()))
  }

  /**
   * The inputs of a workflow nobody passes any to, since another depends on it: their defaults, or what the reader
   * says when it needs one that has none. Never another workflow's input of the same name, which may mean something else.
   */
  const inputsToStart = async (document: ArazzoDocument, workflow: ArazzoWorkflow, dependent: ArazzoWorkflow, path: string, until: AbortSignal): Promise<Record<string, unknown>> => {
    const { schema, defaults, needed } = defaultInputs(document, workflow)
    if (!needed.length) {
      return defaults
    }
    const record = steps.find((candidate) => candidate.path === path)
    if (!options.ask || !record) {
      throw new Error(`it needs ${needed.join(', ')}, and nobody can be asked`)
    }
    const message = `${dependent.workflowId} depends on ${workflow.workflowId}, which runs first with these inputs.`
    return put({ path, message, schema: schema!, document, suggest: defaults }, record, until)
  }

  /** Runs the workflows a workflow depends on, except those that succeeded in this run already. Resolves to why one failed, if it did. */
  const runDependencies = async (document: ArazzoDocument, workflow: ArazzoWorkflow, scope: RunScope, prefix: string, depth: number, until: AbortSignal): Promise<string | undefined> => {
    const first = `${prefix}${runOrder(workflow.steps ?? [], document)[0]?.stepId}`
    // Above the steps that wait for them, in the order they run.
    const at = () => {
      const index = steps.findIndex((record) => record.path === first)
      return index < 0 ? steps.length : index
    }
    const asked = replies.length
    for (const workflowId of workflow.dependsOn ?? []) {
      const needed = resolveWorkflow(document, workflowId, documents)!
      if (!completed.has(needed.workflow)) {
        // What this one receives may be sent by the one that runs first, and an earlier one may have given the address.
        await open(addressed(document, workflow, scope), until)
        const own = `${prefix}←${workflowId}/`
        list(needed.document, needed.workflow, own, depth + 1, at)
        const start = `${own}${runOrder(needed.workflow.steps ?? [], needed.document)[0]?.stepId}`
        let result: Invocation
        try {
          result = await invoke(needed.document, needed.workflow, await inputsToStart(needed.document, needed.workflow, workflow, start, until), own, depth + 1, until, at)
        } catch (reason) {
          if (until.aborted) {
            throw reason
          }
          result = { status: 'failed', inputs: {}, outputs: {}, error: messageOf(reason) }
          const record = steps.find((candidate) => candidate.path === start)
          Object.assign(record ?? {}, { status: 'failed', activity: undefined, error: result.error })
        }
        if (result.status !== 'succeeded') {
          return `Workflow ${workflow.workflowId} was not started, ${workflowId}, which it depends on, failed: ${result.error}`
        }
        kept.add(own)
      }
      remember(scope, workflowId, needed, completed.get(needed.workflow)!)
    }
    // They run once: an answer given in them is no choice of the step that led here, which a retry would compare.
    replies.length = asked
    return undefined
  }

  /** Runs a workflow: first those it depends on, then its steps. `until` is aborted when the run is stopped, or the step invoking the workflow takes too long. */
  const invoke = async (document: ArazzoDocument, workflow: ArazzoWorkflow, inputs: Record<string, unknown>, prefix: string, depth: number, until: AbortSignal, at?: () => number): Promise<Invocation> => {
    list(document, workflow, prefix, depth, at)
    // Prototype-free, so a step may be called anything.
    const scope: RunScope = { document, inputs, outputs: {}, steps: Object.create(null), workflows: Object.create(null) }
    const problem = dependencyProblem(document, workflow)
    underway.push(workflow)
    try {
      const unmet = problem ?? (await runDependencies(document, workflow, scope, prefix, depth, until))
      if (unmet) {
        return { status: 'failed', inputs, outputs: {}, error: unmet }
      }
      options.started?.(document, workflow, inputs)
      const result = await runSteps(document, workflow, scope, prefix, depth, until)
      if (result.status === 'succeeded') {
        // Also one that handed over to another workflow: what it did itself must not be repeated.
        completed.set(workflow, { inputs: scope.inputs, outputs: result.outputs })
      }
      return result
    } finally {
      underway.pop()
    }
  }

  const runSteps = async (document: ArazzoDocument, workflow: ArazzoWorkflow, scope: RunScope, prefix: string, depth: number, until: AbortSignal): Promise<Invocation> => {
    const { inputs } = scope
    const order = runOrder(workflow.steps ?? [], document)
    const retries = new Map<string, number>()
    // Whoever started the workflow answered these already. Not `scope.inputs`: a loop asks again.
    const given = new Set(Object.keys(inputs).filter((name) => inputs[name] !== undefined))
    let error: string | undefined

    /** Hands the run over to the workflow a `goto` names: its outcome is this one's. */
    const goTo = async (action: ArazzoSuccessAction | ArazzoFailureAction, record: StepRun): Promise<Invocation> => {
      const next = resolveWorkflow(document, action.workflowId, documents)
      if (!next) {
        return { status: 'failed', inputs: scope.inputs, outputs: {}, error: `Action ${action.name} goes to the unknown workflow ${action.workflowId}` }
      }
      const result = await invoke(next.document, next.workflow, actionInputs(action), `${record.path}→${action.name}/`, depth + 1, until, below(record))
      // The inputs stay this one's: whoever invoked it knows it by its own name.
      return { ...result, inputs: scope.inputs }
    }
    const actionInputs = (action: ArazzoSuccessAction | ArazzoFailureAction) =>
      Object.fromEntries(resolveReusables<ArazzoParameter>(document, action.parameters).map((parameter) => [parameter.name, fillIn(parameter.value, scope)]))
    const applies = (action: ArazzoSuccessAction | ArazzoFailureAction) => (action.criteria ?? []).every((criterion) => checkCriterion(criterion, scope).met)

    /** Asks what a step that succeeded wants to know, and adds the answers to the workflow's inputs. */
    const askReader = async (question: Ask, record: StepRun): Promise<void> => {
      const names = question.inputs.filter((name) => !given.has(name))
      if (!names.length) {
        return
      }
      const schema = inputsSchema(document, workflow) ?? {}
      const unknown = names.filter((name) => !schema.properties?.[name])
      if (unknown.length) {
        throw new Error(`It asks for ${unknown.join(', ')}, which the workflow has no input for`)
      }
      if (!options.ask) {
        throw new Error(`It needs ${names.join(', ')}, and nobody can be asked`)
      }
      const message = question.message === undefined ? undefined : fillIn(question.message, scope, record.missing)
      const answers = await put(
        {
          path: record.path,
          message: message === undefined ? undefined : typeof message === 'string' ? message : JSON.stringify(message, null, 2),
          schema: pickInputs(schema, (name) => names.includes(name)),
          document,
        },
        record,
        until,
      )
      // A yes to one question is not a yes to another.
      replies.push([record.path, names.map((name) => [name, answers[name] ?? null])])
      // One left out this time has no value, whatever it had the last time round.
      scope.inputs = { ...scope.inputs, ...Object.fromEntries(names.map((name) => [name, answers[name]])) }
      Object.assign(record, { status: 'succeeded', activity: undefined })
    }

    /** Puts the question of a step that succeeded, when it has one. Says whether the run can go on. */
    const answered = async (step: ArazzoStep, record: StepRun): Promise<boolean> => {
      const question = askOf(step, options.askExtension)
      if (!question) {
        return true
      }
      try {
        await askReader(question, record)
        return true
      } catch (reason) {
        Object.assign(record, { status: 'failed', activity: undefined, error: signal.aborted ? 'Stopped' : messageOf(reason) })
        if (until.aborted) {
          throw reason
        }
        error = `Step ${step.stepId} failed: ${record.error}`
        return false
      }
    }

    let index = 0
    const jump = (action: ArazzoSuccessAction | ArazzoFailureAction): boolean => {
      const next = order.findIndex((candidate) => candidate.stepId === action.stepId)
      if (next < 0) {
        error = `Action ${action.name} goes to the unknown step ${action.stepId}`
        return false
      }
      index = next
      return true
    }

    /** What each step chose the last time it succeeded: its action, and the answers given in it or in a workflow it invoked. */
    const choices = new Map<string, string>()
    const choiceOf = (action: ArazzoSuccessAction | undefined, given: unknown[]) => JSON.stringify([action?.name ?? null, given])

    /** Goes where a step that succeeded says: on to a step (`true`), to the end of the workflow, or to another workflow. */
    const follow = async (step: ArazzoStep, record: StepRun, action: ArazzoSuccessAction | undefined, given: unknown[]): Promise<boolean | Invocation> => {
      // Of an earlier attempt.
      error = undefined
      choices.set(step.stepId, choiceOf(action, given))
      if (!action) {
        index = order.indexOf(step) + 1
        return true
      }
      record.action = `${action.name} (${action.type})`
      if (action.type === 'end') {
        return false
      }
      return action.workflowId ? goTo(action, record) : jump(action)
    }

    /**
     * Runs what a `retry` names first. The failed step is only repeated (`true`) when that succeeded and still leads to
     * it: a step that now chooses something else, by the reader's answer or by what it found, is followed instead.
     */
    const prepare = async (action: ArazzoFailureAction, step: ArazzoStep, record: StepRun): Promise<boolean | Invocation> => {
      if (!action.workflowId && (!action.stepId || action.stepId === step.stepId)) {
        return true
      }
      // It no longer waits, and may not be repeated.
      Object.assign(record, { status: 'failed', activity: undefined })
      if (action.workflowId) {
        const first = resolveWorkflow(document, action.workflowId, documents)
        if (!first) {
          error = `Action ${action.name} retries after the unknown workflow ${action.workflowId}`
          return false
        }
        const result = await invoke(first.document, first.workflow, actionInputs(action), `${record.path}→${action.name}/`, depth + 1, until, below(record))
        // Its context is returned to the step, which may read a new token from it.
        remember(scope, action.workflowId, first, result)
        if (result.status !== 'succeeded') {
          error = `Step ${step.stepId} was not retried, workflow ${first.workflow.workflowId} failed: ${result.error}`
          return false
        }
        return true
      }
      const before = order.find((candidate) => candidate.stepId === action.stepId)
      if (!before) {
        error = `Action ${action.name} retries after the unknown step ${action.stepId}`
        return false
      }
      const beforeRecord = steps.find((candidate) => candidate.path === `${prefix}${before.stepId}`)!
      const asked = replies.length
      if (!(await execute(document, workflow, before, beforeRecord, scope, depth, until))) {
        error = `Step ${step.stepId} was not retried, step ${before.stepId} failed: ${beforeRecord.error}`
        return false
      }
      // The last answer was about what the step had found then.
      if (!(await answered(before, beforeRecord))) {
        return false
      }
      const actions = effectiveSuccessActions(document, workflow, before)
      const next = actions.find(applies)
      const given = replies.slice(asked)
      const last = choices.get(before.stepId)
      // One that only runs for the retry has chosen nothing yet: it leads back, unless it asked and acts on the answer.
      const changed = last === undefined ? actions.length > 0 && given.length > 0 : last !== choiceOf(next, given)
      return changed ? follow(before, beforeRecord, next, given) : true
    }

    run: while (index < order.length) {
      const step = order[index]!
      const record = steps.find((candidate) => candidate.path === `${prefix}${step.stepId}`)!
      if (++executed > MAX_STEPS) {
        record.status = 'failed'
        error = record.error = `Stopped after ${MAX_STEPS} steps: the workflow seems to loop`
        break
      }
      await open(addressed(document, workflow, scope), until)
      const asked = replies.length
      const succeeded = await execute(document, workflow, step, record, scope, depth, until)

      if (succeeded) {
        error = undefined
        for (const key of [...retries.keys()].filter((key) => key.startsWith(`${step.stepId}\n`))) {
          retries.delete(key)
        }
        if (!(await answered(step, record))) {
          break
        }
        const next = await follow(step, record, effectiveSuccessActions(document, workflow, step).find(applies), replies.slice(asked))
        if (typeof next === 'object') {
          return next
        }
        if (!next) {
          break
        }
        continue
      }

      error = `Step ${step.stepId} failed: ${record.error}`
      for (const action of effectiveFailureActions(document, workflow, step).filter(applies)) {
        if (action.type === 'retry') {
          const key = `${step.stepId}\n${action.name}`
          const count = retries.get(key) ?? 0
          if (count >= (action.retryLimit ?? 1)) {
            continue
          }
          retries.set(key, count + 1)
          // The server's own Retry-After wins over the action's.
          const seconds = retryAfterOf(evaluateExpression('$response.header.Retry-After', scope)) ?? action.retryAfter ?? 0
          record.status = 'waiting'
          record.activity = `Retry ${count + 1} of ${action.retryLimit ?? 1} in ${seconds} s (${action.name})`
          try {
            await sleep(seconds * 1000, until)
          } catch (reason) {
            Object.assign(record, { status: 'failed', activity: undefined, error: signal.aborted ? 'Stopped' : messageOf(reason) })
            throw reason
          }
          const next = await prepare(action, step, record)
          if (typeof next === 'object') {
            return next
          }
          if (!next) {
            break run
          }
          continue run
        }
        record.action = `${action.name} (${action.type})`
        if (action.type === 'goto') {
          if (action.workflowId) {
            return goTo(action, record)
          }
          if (jump(action)) {
            error = undefined
            continue run
          }
        }
        break
      }
      break
    }

    const missing: string[] = []
    const outputs = fillIn(clone(workflow.outputs ?? {}), scope, missing) as Record<string, unknown>
    return { status: error ? 'failed' : 'succeeded', inputs: scope.inputs, outputs, error }
  }

  /** Runs one step once, and says whether it succeeded. */
  const execute = async (document: ArazzoDocument, workflow: ArazzoWorkflow, step: ArazzoStep, record: StepRun, scope: RunScope, depth: number, until: AbortSignal): Promise<boolean> => {
    until.throwIfAborted()
    Object.assign(record, { status: 'running', activity: undefined, attempt: record.attempt + 1, startedAt: Date.now(), durationMs: undefined, exchange: undefined, criteria: [], outputs: undefined, missing: [], action: undefined, error: undefined })
    scope.exchange = undefined
    const missing: string[] = []
    const target = resolveStepTarget(document, step, documents)
    const receiving = listens(step, target, rootOf(target))
    const observed = isObserved(step)
    const limit = step.timeout ?? (receiving ? DEFAULT_RECEIVE_TIMEOUT : undefined)
    // Stopped with the workflow it is in, or on its own when it takes too long.
    const controller = new AbortController()
    const stop = () => controller.abort(until.reason)
    until.addEventListener('abort', stop)
    let awaited = receiving ? 'No matching message' : 'No answer'
    const timer = limit === undefined ? undefined : deadline(limit, () => controller.abort(new Error(`${awaited} within ${limit / 1000} s`)))
    if (timer) {
      deadlines.add(timer)
    }
    try {
      if (observed && !receiving) {
        throw new Error('Only a message on a channel can be observed, not a call')
      }
      const parameters: ParameterValue[] = parametersOf(document, workflow, step, target).map((parameter) => ({
        name: parameter.name,
        in: parameter.in,
        value: fillIn(parameter.value, scope, missing),
      }))
      // Others send the message of an observed step, so what it would send need not have its values.
      const body = observed ? undefined : step.requestBody
      // The one it is sent with, when the step leaves it to the operation.
      const root = rootOf(target)
      const contentType = target?.kind === 'operation' && root ? contentTypeOf({ target, root, parameters, contentType: body?.contentType }) : body?.contentType
      const payload = body?.payload === undefined ? undefined : applyReplacements(parseTemplate(fillIn(clone(body.payload), scope, missing), body.contentType), body, contentType, scope, missing)

      if (target?.kind === 'workflow') {
        const next = resolveWorkflow(document, step.workflowId, documents)
        if (!next) {
          throw new Error(`Workflow ${step.workflowId} is not loaded`)
        }
        const inputs = Object.fromEntries(parameters.map((parameter) => [parameter.name, parameter.value]))
        const result = await invoke(next.document, next.workflow, inputs, `${record.path}/`, depth + 1, controller.signal, below(record))
        remember(scope, step.workflowId!, next, result)
        if (result.status !== 'succeeded') {
          throw new Error(result.error ?? `Workflow ${next.workflow.workflowId} failed`)
        }
        // Also when it went on to another workflow, which gave its outcome.
        completed.set(next.workflow, result)
      } else {
        if (!target || !root) {
          throw new Error(target ? `${target.identifier} was not found in the loaded documents` : 'The step has no target')
        }
        if (target.kind === 'operation') {
          scope.exchange = await http({ target, root, parameters, body: payload, contentType: body?.contentType, signal: controller.signal })
        } else if (receiving) {
          const correlation = step.correlationId === undefined ? undefined : fillIn(step.correlationId, scope)
          if (step.correlationId !== undefined && (correlation === undefined || correlation === null || correlation === '')) {
            throw new Error(`The correlation id ${step.correlationId} has no value, so no message can be matched`)
          }
          const channel = withParameters(target, root, parameters)
          const through = isHub(channel, root) ? 'hub' : 'broker bridge'
          awaited = `The ${through} did not answer`
          record.activity = `Waiting for the ${through}`
          // One whose address was not known before this step, or is that of a step a `retry` runs first.
          await open([channel], controller.signal, true)
          await untilStopped(opening.get(channelKey(channel, root)) ?? Promise.resolve(), controller.signal)
          awaited = 'No matching message'
          record.status = 'waiting'
          record.activity = `Waiting for a message${correlation === undefined ? '' : ` about ${correlation}`}, up to ${limit! / 1000} s`
          if (observed && !seen.has(record.path)) {
            seen.set(record.path, new Set())
          }
          const message = await channels.receive(channel, root, correlation, controller.signal, seen.get(record.path))
          record.status = 'running'
          scope.exchange = { message }
        } else if (actionOf(step, target, root) === 'send') {
          const header = Object.fromEntries(parameters.filter((parameter) => parameter.in === 'header' && parameter.value !== undefined).map((parameter) => [parameter.name, String(parameter.value)]))
          const message = { header, payload }
          const channel = withParameters(target, root, parameters, (expression) => evaluateExpression(expression, { ...scope, exchange: { message } }))
          await channels.send(channel, root, message, controller.signal)
          scope.exchange = { message }
        } else {
          throw new Error('The step says neither send nor receive')
        }
      }
      record.exchange = scope.exchange
      // Even when what it called did not notice.
      controller.signal.throwIfAborted()

      record.criteria = (step.successCriteria ?? []).map((criterion) => checkCriterion(criterion, scope))
      const status = scope.exchange?.statusCode
      const unmet = record.criteria.find((criterion) => !criterion.met)
      if (unmet) {
        throw new Error(`${status === undefined ? '' : `${status}: `}${unmet.error ?? `${unmet.condition} does not hold`}`)
      }
      // Without criteria of its own, an HTTP step succeeds the way HTTP does.
      if (!record.criteria.length && status !== undefined && (status < 200 || status > 299)) {
        throw new Error(`HTTP ${status}`)
      }

      // The outputs of a step that invokes a workflow may read that workflow's as `$outputs`.
      const outputs = step.workflowId ? (scope.workflows[step.workflowId]?.outputs ?? {}) : scope.outputs
      record.outputs = fillIn(clone(step.outputs ?? {}), { ...scope, outputs }, missing) as Record<string, unknown>
      scope.steps[step.stepId] = { outputs: record.outputs }
      record.status = 'succeeded'
      return true
    } catch (error) {
      record.status = 'failed'
      record.error = signal.aborted ? 'Stopped' : messageOf(controller.signal.aborted ? controller.signal.reason : error)
      if (until.aborted) {
        throw until.reason
      }
      return false
    } finally {
      if (timer) {
        timer.pause()
        deadlines.delete(timer)
      }
      until.removeEventListener('abort', stop)
      record.exchange ??= scope.exchange
      record.missing = [...new Set(missing)]
      record.activity = undefined
      record.durationMs = Date.now() - record.startedAt!
    }
  }

  const start = resolveWorkflow(options.document, options.workflowId, documents)
  const stopListening = () => listening.abort(signal.reason)
  signal.addEventListener('abort', stopListening)
  try {
    if (!start) {
      return { status: 'failed', outputs: {}, error: `Workflow ${options.workflowId} was not found` }
    }
    const problem = dependencyProblem(start.document, start.workflow)
    if (problem) {
      return { status: 'failed', outputs: {}, error: problem }
    }
    list(start.document, start.workflow, '', 0)
    signal.throwIfAborted()
    // Listen first: a message may be sent as soon as the first step's call is made.
    await open(receives(start.document, start.workflow), signal)
    return await invokeRoot()
  } catch (error) {
    return signal.aborted ? { status: 'stopped', outputs: {}, error: 'Stopped' } : { status: 'failed', outputs: {}, error: messageOf(error) }
  } finally {
    signal.removeEventListener('abort', stopListening)
    listening.abort(new Error('The run ended'))
    channels.close?.()
    for (const record of steps) {
      if (record.status === 'pending') {
        record.status = 'skipped'
      }
    }
  }

  async function invokeRoot(): Promise<RunResult> {
    steps.splice(0)
    const { status, outputs, error } = await invoke(start!.document, start!.workflow, options.inputs, '', 0, signal)
    return { status, outputs, error }
  }
}
