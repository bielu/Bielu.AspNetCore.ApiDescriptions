import { exampleFromSchema } from '@bielu/scalar-core'
import { LosslessNumber, parse } from 'lossless-json'

import { buildJsonRpcRequest, exampleRequestParams, type RequestParam } from './request'
import type { OpenRpcContentDescriptor, OpenRpcServer, ParamStructure, Resolution, ResolvedMethod, UnresolvedReason } from './resolve'

/**
 * What the try-it console adds to the method view's request building (`request.ts`): the editor's params as
 * JSON text in one of two shapes, a skeleton from the param schemas, and the server URL to call. The request
 * itself is always built by `buildJsonRpcRequest`, so the console sends what the method's examples show.
 */

/** The shape the editor holds the params in: an object by name, or an array by position. */
export type ParamShape = 'object' | 'array'

/** The transports the console can call a server on. */
export type TransportKind = 'websocket' | 'http'

/** A Server Variable Object. */
export type ServerVariable = { default: string; enum?: string[]; description?: string }

/**
 * The shape a method's params start in. `by-position` is an array and `by-name` an object; `either` lets the
 * caller pick, and starts as an object, since names survive params being added or reordered.
 */
export const defaultParamShape = (structure: ParamStructure | undefined): ParamShape =>
  structure === 'by-position' ? 'array' : 'object'

/** Whether the caller may switch between object and array params. */
export const canToggleParamShape = (structure: ParamStructure | undefined): boolean =>
  structure !== 'by-name' && structure !== 'by-position'

/** The `paramStructure` that makes `buildJsonRpcRequest` produce the given shape. */
const structureFor = (shape: ParamShape): ParamStructure => (shape === 'array' ? 'by-position' : 'by-name')

/** The method's param names, in order; an unresolved param has none. */
export const paramNames = (params: Resolution<OpenRpcContentDescriptor>[]): (string | undefined)[] =>
  params.map((param) => (param.ok ? param.value.name : undefined))

/** The params that are references the view could not follow, with their 1-based positions. */
export const unresolvedParams = (method: ResolvedMethod): { position: number; ref: string; reason: UnresolvedReason }[] =>
  method.params.flatMap((param, index) => (param.ok ? [] : [{ position: index + 1, ref: param.ref, reason: param.reason }]))

/** Whether a schema carries a value of its own (default, example, enum, const) rather than a placeholder. */
const hasOwnValue = (schema: unknown): boolean => {
  if (typeof schema !== 'object' || schema === null) {
    return false
  }
  const record = schema as Record<string, unknown>
  return (
    record.default !== undefined ||
    record.example !== undefined ||
    record.const !== undefined ||
    (Array.isArray(record.examples) && record.examples.length > 0) ||
    (Array.isArray(record.enum) && record.enum.length > 0)
  )
}

/**
 * Params built from the param schemas, as `buildJsonRpcRequest` takes them. A required param gets a placeholder
 * from its schema (internal `$ref`s in it followed through the document); an optional one only when its schema
 * gives a value of its own, so a made-up value (say `0` for a rounding precision) never overrides the server's
 * default.
 */
export const skeletonRequestParams = (document: unknown, params: Resolution<OpenRpcContentDescriptor>[]): RequestParam[] =>
  params.map((param) => {
    if (!param.ok) {
      return {}
    }
    const { name, required, schema } = param.value
    return required === true || hasOwnValue(schema)
      ? { name, value: exampleFromSchema((document ?? {}) as Record<string, unknown>, (schema ?? {}) as Record<string, unknown>) }
      : { name }
  })

/** The params a request built from these would carry, in the given shape. */
export const shapeParams = (method: string, params: RequestParam[], shape: ParamShape): Record<string, unknown> | unknown[] =>
  buildJsonRpcRequest(method, params, structureFor(shape), null).params

/**
 * The editor's starting params: the example pairing's (the first by default) when it resolves, else a skeleton
 * from the schemas, in the given shape. Example params that could not be read are listed, so the console can say
 * so.
 */
export const initialParams = (
  document: unknown,
  method: ResolvedMethod,
  shape: ParamShape,
  exampleIndex = 0,
): { value: Record<string, unknown> | unknown[]; unresolved: string[]; external: string[] } => {
  const pairing = method.examples[exampleIndex]
  if (pairing?.ok) {
    const example = exampleRequestParams(method.params, pairing.value.params)
    return { value: shapeParams(method.name, example.params, shape), unresolved: example.unresolved, external: example.external }
  }
  return {
    value: shapeParams(method.name, skeletonRequestParams(document, method.params), shape),
    unresolved: pairing && !pairing.ok ? [pairing.ref] : [],
    external: [],
  }
}

/**
 * Turns the editor's params back into the params `buildJsonRpcRequest` takes: an object's members by name, an
 * array's entries by position, named after the method's params where it has one there.
 */
export const toRequestParams = (value: Record<string, unknown> | unknown[], names: (string | undefined)[]): RequestParam[] =>
  Array.isArray(value)
    ? value.map((entry, index) => ({ name: names[index], value: entry }))
    : Object.entries(value).map(([name, entry]) => ({ name, value: entry }))

/** The `paramStructure` that sends the editor's params in the shape the caller wrote them. */
export const structureOf = (value: Record<string, unknown> | unknown[]): ParamStructure => (Array.isArray(value) ? 'by-position' : 'by-name')

/**
 * Converts the editor's params between the two shapes, by the method's param order. Values the other shape has
 * no place for are kept at the end: as `argN` names, or after the declared positions. Every value keeps a key of
 * its own: a position without a declared name, or whose name an earlier position already took, gets the first
 * `argN` (from its own index up) that no param is named.
 */
export const reshapeParams = (
  method: string,
  value: Record<string, unknown> | unknown[],
  names: (string | undefined)[],
  shape: ParamShape,
): Record<string, unknown> | unknown[] => {
  if (Array.isArray(value) === (shape === 'array')) {
    return value
  }
  if (Array.isArray(value)) {
    const taken = new Set<string>()
    const keyOf = (index: number): string => {
      const declared = names[index]
      if (declared !== undefined && !taken.has(declared)) {
        return declared
      }
      let n = index
      while (taken.has(`arg${n}`) || names.includes(`arg${n}`)) {
        n++
      }
      return `arg${n}`
    }
    return Object.fromEntries(
      value.map((entry, index) => {
        const key = keyOf(index)
        taken.add(key)
        return [key, entry]
      }),
    )
  }
  const byName = new Map(Object.entries(value))
  const ordered: RequestParam[] = names.map((name) => (name !== undefined && byName.has(name) ? { name, value: byName.get(name) } : { name }))
  const extra = [...byName].filter(([name]) => !names.includes(name)).map(([name, entry]) => ({ name, value: entry }))
  return shapeParams(method, [...ordered, ...extra], shape)
}

/** The outcome of reading the editor's text. */
export type ParsedParams = { ok: true; value: Record<string, unknown> | unknown[] | undefined } | { ok: false; error: string }

/**
 * Reads the params editor. Empty text means no params; otherwise it must be valid JSON and, as JSON-RPC 2.0
 * requires, a structured value: an object, or an array, matching `paramStructure` when that names one.
 */
export const parseParams = (text: string, structure: ParamStructure | undefined): ParsedParams => {
  const trimmed = text.trim()
  if (!trimmed) {
    return { ok: true, value: undefined }
  }
  let value: unknown
  try {
    value = parse(trimmed, null, {
      parseNumber: (token) => {
        const number = Number(token)
        return Number.isFinite(number) && String(number) === token ? number : new LosslessNumber(token)
      },
      onDuplicateKey: ({ newValue }) => newValue,
    })
  } catch (error) {
    return { ok: false, error: `The params are not valid JSON: ${error instanceof Error ? error.message : String(error)}` }
  }
  if (typeof value !== 'object' || value === null || value instanceof LosslessNumber) {
    return { ok: false, error: 'The params must be a JSON object (by name) or a JSON array (by position).' }
  }
  if (structure === 'by-name' && Array.isArray(value)) {
    return { ok: false, error: 'This method takes its params by name: send a JSON object.' }
  }
  if (structure === 'by-position' && !Array.isArray(value)) {
    return { ok: false, error: 'This method takes its params by position: send a JSON array.' }
  }
  return { ok: true, value: value as Record<string, unknown> | unknown[] }
}

/** The transport a server URL is called on, from its scheme; undefined for a scheme the console cannot call. */
export const transportOf = (url: string): TransportKind | undefined => {
  const scheme = /^([a-z][a-z0-9+.-]*):/i.exec(url.trim())?.[1]?.toLowerCase()
  if (scheme === 'ws' || scheme === 'wss') {
    return 'websocket'
  }
  if (scheme === 'http' || scheme === 'https') {
    return 'http'
  }
  return undefined
}

/** A server's variables (the Server Object's `variables`), read defensively: the document is untrusted input. */
export const serverVariables = (server: OpenRpcServer | undefined): Record<string, ServerVariable> => {
  const variables = (server as { variables?: unknown } | undefined)?.variables
  if (typeof variables !== 'object' || variables === null || Array.isArray(variables)) {
    return {}
  }
  return Object.fromEntries(
    Object.entries(variables).flatMap(([name, variable]): [string, ServerVariable][] => {
      if (typeof variable !== 'object' || variable === null) {
        return []
      }
      const record = variable as Record<string, unknown>
      return [
        [
          name,
          {
            default: record.default === undefined ? '' : String(record.default),
            enum: Array.isArray(record.enum) ? record.enum.map(String) : undefined,
            description: typeof record.description === 'string' ? record.description : undefined,
          },
        ],
      ]
    }),
  )
}

/** A server's variables at their defaults. */
export const defaultVariables = (server: OpenRpcServer | undefined): Record<string, string> =>
  Object.fromEntries(Object.entries(serverVariables(server)).map(([name, variable]) => [name, variable.default]))

/** The server URL with each `{variable}` replaced by its value; a variable with no value is left as written. */
export const substituteVariables = (url: string, values: Record<string, string>): string =>
  url.replace(/\{([^{}]+)\}/g, (match, name: string) => (Object.prototype.hasOwnProperty.call(values, name) ? values[name]! : match))
