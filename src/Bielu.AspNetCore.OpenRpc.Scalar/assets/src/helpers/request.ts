import type { OpenRpcContentDescriptor, OpenRpcExample, ParamStructure, Resolution } from './resolve'

/** A JSON-RPC 2.0 request id. */
export type JsonRpcId = string | number

/** A JSON-RPC 2.0 request object. A notification has no `id`. */
export type JsonRpcRequest = {
  jsonrpc: '2.0'
  method: string
  params: Record<string, unknown> | unknown[]
  id?: JsonRpcId
}

/**
 * One param of a call, in the method's param order: its name (from the method's content descriptor) and its
 * value. `value: undefined` means the param is not given.
 */
export type RequestParam = { name?: string; value?: unknown }

/**
 * Builds the JSON-RPC 2.0 request object for a call, shaped by the method's `paramStructure`:
 *
 * - `by-name`: `params` is an object of the given params by name.
 * - `by-position`: `params` is an array in the method's param order. A param not given before one that is
 *   becomes `null`, so later values keep their positions; params not given at the end are left off.
 * - `either` (the default when the method says nothing): by name, as an object, unless a param has no name, when
 *   only a positional call can carry it.
 *
 * A given param without a name forces an array whatever `paramStructure` says, since an object cannot carry it. A
 * method without params gets `{}` or `[]`, never an omitted `params`, so the body always shows its shape.
 *
 * `id` defaults to `1`; pass `null` for a notification, which has no `id` and gets no response.
 *
 * @example
 * buildJsonRpcRequest('add', [{ name: 'a', value: 1 }, { name: 'b', value: 2 }], 'by-position')
 * // → { jsonrpc: '2.0', method: 'add', params: [1, 2], id: 1 }
 */
export const buildJsonRpcRequest = (
  method: string,
  params: RequestParam[],
  paramStructure: ParamStructure = 'either',
  id: JsonRpcId | null = 1,
): JsonRpcRequest => {
  const named = params.every((param) => param.value === undefined || (typeof param.name === 'string' && param.name !== ''))
  const byName = named && paramStructure !== 'by-position'
  const request: JsonRpcRequest = {
    jsonrpc: '2.0',
    method,
    params: byName ? byNameParams(params) : byPositionParams(params),
  }
  if (id !== null) {
    request.id = id
  }
  return request
}

const byNameParams = (params: RequestParam[]): Record<string, unknown> =>
  Object.fromEntries(params.filter((param) => param.value !== undefined).map((param) => [param.name!, param.value]))

const byPositionParams = (params: RequestParam[]): unknown[] => {
  let last = params.length - 1
  while (last >= 0 && params[last]!.value === undefined) {
    last--
  }
  return params.slice(0, last + 1).map((param) => (param.value === undefined ? null : param.value))
}

/** The outcome of pairing an example's params with the method's: the request params, and what went wrong. */
export type ExampleRequestParams = {
  params: RequestParam[]
  /** References among the example's params that could not be followed, so the request leaves them out. */
  unresolved: string[]
  /** Example params whose value is only at an `externalValue` URL, so the request leaves them out. */
  external: string[]
  /**
   * Example params the request leaves out because another one already fills the same method param, or already
   * carries the same name (a by-name request can hold only one of them). Named by their name, or `#<position>`.
   */
  conflicts: string[]
}

/**
 * Pairs an Example Pairing's params with the method's params, in the method's order, for
 * {@link buildJsonRpcRequest}. Example params named after a method param take that param first; the others then
 * take the method param at their own position, if it is still free. A method param without a matching example
 * value is not given. Example params past the method's params are appended in their own order, so nothing in the
 * example is lost; one that would fill a param already taken, or repeat a name, is reported in `conflicts` instead
 * of being sent as an argument it is not.
 */
export const exampleRequestParams = (
  methodParams: Resolution<OpenRpcContentDescriptor>[],
  exampleParams: Resolution<OpenRpcExample>[],
): ExampleRequestParams => {
  const names = methodParams.map((param) => (param.ok ? param.value.name : undefined))
  const values: (RequestParam | undefined)[] = names.map(() => undefined)
  const extra: RequestParam[] = []
  const unresolved: string[] = []
  const external: string[] = []
  const conflicts: string[] = []

  const usable: { index: number; name?: string; value: unknown }[] = []
  exampleParams.forEach((example, index) => {
    if (!example.ok) {
      unresolved.push(example.ref)
      return
    }
    const { name, value, externalValue } = example.value
    if (value === undefined && typeof externalValue === 'string') {
      external.push(name ?? externalValue)
      return
    }
    usable.push({ index, name, value })
  })

  const label = (example: { index: number; name?: string }) => example.name ?? `#${example.index + 1}`
  const knows = (name: string | undefined): name is string => !!name && names.includes(name)

  // The names the request already carries, whether in a method param's slot or as an extra argument: a by-name
  // request can hold each only once.
  const taken = new Set<string>()

  // Named after a method param: that param is theirs, whatever their position.
  for (const example of usable.filter((example) => knows(example.name))) {
    const slot = names.indexOf(example.name!)
    if (values[slot] === undefined) {
      values[slot] = { name: example.name, value: example.value }
      taken.add(example.name!)
    } else {
      conflicts.push(label(example))
    }
  }

  // The rest by position: a free method param, or past the method's params an extra argument. A method param whose
  // own name is unknown (its reference could not be followed) carries the example param's name instead, so that
  // name must still be free too.
  for (const example of usable.filter((example) => !knows(example.name))) {
    const inSlot = example.index < values.length
    const name = inSlot ? (names[example.index] ?? example.name) : example.name
    if ((inSlot && values[example.index] !== undefined) || (name !== undefined && taken.has(name))) {
      conflicts.push(label(example))
      continue
    }
    if (name !== undefined) {
      taken.add(name)
    }
    if (inSlot) {
      values[example.index] = { name, value: example.value }
    } else {
      extra.push({ name, value: example.value })
    }
  }

  return {
    params: [...values.map((value, index) => value ?? { name: names[index] }), ...extra],
    unresolved,
    external,
    conflicts,
  }
}
