/**
 * Reference resolution for OpenRPC documents.
 *
 * OpenRPC lets a document point at a reusable object through a Reference Object, `{ "$ref": "#/components/…" }`:
 * methods, content descriptors (params and results), errors, examples, example pairings, links, schemas and
 * tags. The functions here follow internal references (`#/…`), through chains of references, and stop on a
 * cycle. Whatever they cannot follow (an external reference, a pointer to nothing, a cycle) comes back as an
 * {@link Unresolved} value the view must show as a visible "Unresolved reference" marker: nothing is ever
 * silently dropped.
 */

/** A Reference Object. */
export type Reference = { $ref: string }

/** Why a reference could not be followed. */
export type UnresolvedReason =
  /** The reference points outside the document (another file or URL); the view never fetches. */
  | 'external'
  /** The JSON Pointer leads nowhere in the document. */
  | 'missing'
  /** The reference leads, through other references, back to itself. */
  | 'cycle'
  /** The reference leads through more references in a row than the view follows (see {@link MAX_CHAIN}). */
  | 'limit'

/** A reference that could not be followed, kept so the view can show it in place. */
export type Unresolved = { ok: false; ref: string; reason: UnresolvedReason }

/** A followed reference (or an inline object): the object, and the reference it was reached through, if any. */
export type Resolved<T> = { ok: true; value: T; ref?: string }

/** The outcome of resolving a value that may be a Reference Object. Callers must handle both cases. */
export type Resolution<T> = Resolved<T> | Unresolved

/** A Tag Object. */
export type OpenRpcTag = { name?: string; summary?: string; description?: string }

/** A Content Descriptor Object: a param or a result. `required` defaults to `false`. */
export type OpenRpcContentDescriptor = {
  name?: string
  summary?: string
  description?: string
  required?: boolean
  deprecated?: boolean
  schema?: unknown
}

/** An Error Object. `data` is a value (any JSON), not a schema. */
export type OpenRpcError = { code?: number; message?: string; data?: unknown }

/** An Example Object. */
export type OpenRpcExample = {
  name?: string
  summary?: string
  description?: string
  value?: unknown
  externalValue?: string
}

/** A Link Object. */
export type OpenRpcLink = {
  name?: string
  summary?: string
  description?: string
  method?: string
  params?: unknown
  server?: { url?: string; name?: string }
}

/** A Server Object. */
export type OpenRpcServer = { name?: string; url?: string; summary?: string; description?: string }

/** How a method takes its params: an object by name, an array by position, or either (the default). */
export type ParamStructure = 'by-name' | 'by-position' | 'either'

/** An Example Pairing Object with its examples resolved. */
export type ResolvedExamplePairing = {
  name?: string
  summary?: string
  description?: string
  params: Resolution<OpenRpcExample>[]
  /** Absent for a notification's pairing, which has no result. */
  result?: Resolution<OpenRpcExample>
  /** The pairing object as written, for its `x-*` extensions. */
  source: Record<string, unknown>
}

/** A Method Object with every reference inside it resolved, or marked unresolved, in document order. */
export type ResolvedMethod = {
  name: string
  summary?: string
  description?: string
  deprecated: boolean
  /** As written, or `either` when absent or unknown. */
  paramStructure: ParamStructure
  tags: Resolution<OpenRpcTag>[]
  params: Resolution<OpenRpcContentDescriptor>[]
  /** Absent for a notification (OpenRPC 1.3+ makes `result` optional). */
  result?: Resolution<OpenRpcContentDescriptor>
  errors: Resolution<OpenRpcError>[]
  links: Resolution<OpenRpcLink>[]
  examples: Resolution<ResolvedExamplePairing>[]
  /** The method's own servers when it has any, otherwise the document's. */
  servers: OpenRpcServer[]
  /** Whether {@link servers} are the method's own, overriding the document's. */
  serversOverridden: boolean
  /** The method object as written (after following its reference), for its `x-*` extensions. */
  source: Record<string, unknown>
}

/** Guards against absurd reference chains even without a cycle. */
export const MAX_CHAIN = 32

const isRecord = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null && !Array.isArray(value)

/** Whether a value is a Reference Object (an object with a string `$ref`). */
export const isReference = (value: unknown): value is Reference =>
  isRecord(value) && typeof value.$ref === 'string'

/** Decodes a JSON Pointer's segments (`~1` → `/`, `~0` → `~`), percent-decoding the URI fragment first. */
const pointerSegments = (pointer: string): string[] => {
  let decoded = pointer
  try {
    decoded = decodeURIComponent(pointer)
  } catch {
    // A malformed percent escape is read literally.
  }
  return decoded === ''
    ? []
    : decoded
        .replace(/^\//, '')
        .split('/')
        .map((segment) => segment.replace(/~1/g, '/').replace(/~0/g, '~'))
}

/** Reads one step of a JSON Pointer, without walking into inherited properties. */
const step = (node: unknown, segment: string): unknown =>
  (isRecord(node) || Array.isArray(node)) && Object.prototype.hasOwnProperty.call(node, segment)
    ? (node as Record<string, unknown>)[segment]
    : undefined

/**
 * Follows a reference through the document: an internal one (`#/components/schemas/Statistics`), and on through
 * any references the target is itself, until a non-reference value. Returns that value with the first reference,
 * or an {@link Unresolved} value saying why it could not: `external` for anything not starting with `#`, `missing`
 * when the pointer leads nowhere, `cycle` when the chain returns to a reference it already followed, `limit` when
 * it goes on through more than {@link MAX_CHAIN} references without either.
 *
 * @example
 * resolveRef(document, '#/components/contentDescriptors/A')
 * // → { ok: true, value: { name: 'a', schema: { type: 'number' } }, ref: '#/components/contentDescriptors/A' }
 */
export const resolveRef = (document: unknown, ref: string): Resolution<unknown> => {
  const seen = new Set<string>()
  let current = ref
  for (;;) {
    if (!current.startsWith('#')) {
      return { ok: false, ref, reason: 'external' }
    }
    if (seen.has(current)) {
      return { ok: false, ref, reason: 'cycle' }
    }
    if (seen.size >= MAX_CHAIN) {
      return { ok: false, ref, reason: 'limit' }
    }
    seen.add(current)
    const target = pointerSegments(current.slice(1)).reduce<unknown>(step, document)
    if (target === undefined) {
      return { ok: false, ref, reason: 'missing' }
    }
    if (!isReference(target)) {
      return { ok: true, value: target, ref }
    }
    current = target.$ref
  }
}

/**
 * Resolves a value that may be a Reference Object: an inline object comes back as is, a reference as what it
 * points to (see {@link resolveRef}). A reference to something that is not an object is `missing`, since every
 * object OpenRPC lets you reference is one.
 */
export const resolveValue = <T = Record<string, unknown>>(document: unknown, value: unknown): Resolution<T> => {
  if (!isReference(value)) {
    return { ok: true, value: (isRecord(value) ? value : {}) as T }
  }
  const resolution = resolveRef(document, value.$ref)
  if (!resolution.ok) {
    return resolution
  }
  return isRecord(resolution.value)
    ? { ok: true, value: resolution.value as T, ref: value.$ref }
    : { ok: false, ref: value.$ref, reason: 'missing' }
}

/** Resolves every entry of a list that may hold references; a missing or non-array list is empty. */
export const resolveList = <T = Record<string, unknown>>(document: unknown, list: unknown): Resolution<T>[] =>
  Array.isArray(list) ? list.map((entry) => resolveValue<T>(document, entry)) : []

const text = (value: unknown): string | undefined => (typeof value === 'string' && value ? value : undefined)

const paramStructureOf = (value: unknown): ParamStructure =>
  value === 'by-name' || value === 'by-position' ? value : 'either'

const serversOf = (value: unknown): OpenRpcServer[] =>
  Array.isArray(value) ? value.filter((server): server is OpenRpcServer => isRecord(server) && typeof server.url === 'string') : []

const resolvePairing = (document: unknown, pairing: Record<string, unknown>): ResolvedExamplePairing => ({
  name: text(pairing.name),
  summary: text(pairing.summary),
  description: text(pairing.description),
  params: resolveList<OpenRpcExample>(document, pairing.params),
  result: pairing.result === undefined ? undefined : resolveValue<OpenRpcExample>(document, pairing.result),
  source: pairing,
})

/**
 * Resolves one entry of the document's `methods`: the method itself when it is a reference, then every reference
 * inside it (tags, params, result, errors, links, examples and the examples of each pairing). Each of those is a
 * {@link Resolution}, so an unresolved one is kept in its place. The method's servers fall back to the
 * document's. A method reference that cannot be followed returns the {@link Unresolved} value.
 *
 * @example
 * const method = resolveMethod(document, document.methods[0])
 * if (method.ok) method.value.params.forEach((param) => param.ok ? param.value.name : param.ref)
 */
export const resolveMethod = (document: unknown, entry: unknown): Resolution<ResolvedMethod> => {
  const resolution = resolveValue(document, entry)
  if (!resolution.ok) {
    return resolution
  }
  const method = resolution.value
  const ownServers = serversOf(method.servers)
  const documentServers = isRecord(document) ? serversOf(document.servers) : []
  return {
    ok: true,
    ref: resolution.ref,
    value: {
      name: text(method.name) ?? (resolution.ref ? resolution.ref.slice(resolution.ref.lastIndexOf('/') + 1) : ''),
      summary: text(method.summary),
      description: text(method.description),
      deprecated: method.deprecated === true,
      paramStructure: paramStructureOf(method.paramStructure),
      tags: resolveList<OpenRpcTag>(document, method.tags),
      params: resolveList<OpenRpcContentDescriptor>(document, method.params),
      result: method.result === undefined ? undefined : resolveValue<OpenRpcContentDescriptor>(document, method.result),
      errors: resolveList<OpenRpcError>(document, method.errors),
      links: resolveList<OpenRpcLink>(document, method.links),
      examples: resolveList(document, method.examples).map((pairing) =>
        pairing.ok ? { ...pairing, value: resolvePairing(document, pairing.value) } : pairing,
      ),
      servers: ownServers.length ? ownServers : documentServers,
      serversOverridden: ownServers.length > 0,
      source: method,
    },
  }
}

/**
 * The component a reference names, when it is an internal reference straight into a component map
 * (`#/components/schemas/Statistics` → `{ group: 'schemas', name: 'Statistics' }`); otherwise `undefined`.
 */
export const componentOf = (ref: string): { group: string; name: string } | undefined => {
  if (!ref.startsWith('#')) {
    return undefined
  }
  const segments = pointerSegments(ref.slice(1))
  return segments.length === 3 && segments[0] === 'components' && segments[1] && segments[2]
    ? { group: segments[1], name: segments[2] }
    : undefined
}

/** A sentence saying why a reference could not be followed, for the marker's tooltip. */
export const describeUnresolved = (reason: UnresolvedReason): string =>
  reason === 'external'
    ? 'It points outside this document, which the view does not fetch.'
    : reason === 'cycle'
      ? 'It leads back to itself through other references.'
      : reason === 'limit'
        ? `It leads through more than ${MAX_CHAIN} references in a row, more than the view follows.`
        : 'Nothing in the document is at that location.'

/**
 * The entries of the document's `methods` the sidebar lists, in the same order: those with a `$ref` or a name,
 * as `methodsOf` in `navigation.ts` keeps them. The page pairs them with the sidebar entries by position.
 */
export const methodEntries = (document: unknown): unknown[] =>
  isRecord(document) && Array.isArray(document.methods)
    ? document.methods.filter(
        (method) => isRecord(method) && (typeof method.$ref === 'string' || (typeof method.name === 'string' && method.name !== '')),
      )
    : []
