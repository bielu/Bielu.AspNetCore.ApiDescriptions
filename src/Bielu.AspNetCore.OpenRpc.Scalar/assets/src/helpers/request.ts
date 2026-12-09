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
}

/**
 * Pairs an Example Pairing's params with the method's params, in the method's order, for
 * {@link buildJsonRpcRequest}. An example param is matched by name when it has one that the method knows, and
 * otherwise by position. A method param without a matching example value is not given. Example params that
 * match no method param are appended in their own order, so nothing in the example is lost.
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
    const byName = name ? names.indexOf(name) : -1
    const position = byName >= 0 ? byName : index
    if (position >= 0 && position < values.length && values[position] === undefined) {
      values[position] = { name: names[position] ?? name, value }
    } else {
      extra.push({ name, value })
    }
  })

  return {
    params: [...values.map((value, index) => value ?? { name: names[index] }), ...extra],
    unresolved,
    external,
  }
}
