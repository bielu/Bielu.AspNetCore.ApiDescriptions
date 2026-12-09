import { componentAnchor } from './format'
import { componentOf, isReference, resolveRef, type UnresolvedReason } from './resolve'

/**
 * A small JSON Schema renderer's model: what a param's, result's or component's schema looks like to a reader.
 * The OpenRPC view draws it with `OpenRpcSchema.vue`.
 */

/** A `$ref` inside a schema. */
export type SchemaReference = {
  ref: string
  /** The component's name, for a reference straight into `#/components/schemas`. */
  name?: string
  /** The id of the component's section (`<documentId>/components/schemas/<name>`), when the view knows it. */
  anchor?: string
  /** Why the reference could not be followed, when it could not. */
  unresolved?: UnresolvedReason
}

/** A property of an object schema. */
export type SchemaProperty = { name: string; required: boolean; node: SchemaNode }

/** A `oneOf`/`anyOf`/`allOf` with its options. */
export type SchemaCombinator = { keyword: 'oneOf' | 'anyOf' | 'allOf'; options: SchemaNode[] }

/** One schema, described. */
export type SchemaNode = {
  /** `number`, `string | null`, `number[]`, `object`; absent when the schema says nothing about it. */
  type?: string
  title?: string
  description?: string
  /** Short facts: format, allowed values, default, bounds, pattern. */
  details: string[]
  deprecated: boolean
  /** Set when the schema is a reference. */
  reference?: SchemaReference
  /**
   * What the reference points to, described, when it could be followed and is not already being described
   * further up (a recursive schema ends at the link).
   */
  target?: SchemaNode
  properties: SchemaProperty[]
  /** The items of an array whose items are worth a section of their own (an object, a reference, a choice). */
  items?: SchemaNode
  combinators: SchemaCombinator[]
}

/** Nesting deeper than this is described no further. */
const MAX_DEPTH = 8

const COMBINATORS = ['oneOf', 'anyOf', 'allOf'] as const

type Schema = Record<string, unknown>

const isSchema = (value: unknown): value is Schema => typeof value === 'object' && value !== null && !Array.isArray(value)

const json = (value: unknown): string => {
  const text = JSON.stringify(value)
  return text === undefined ? String(value) : text
}

const typeName = (type: unknown): string | undefined =>
  Array.isArray(type) ? type.map(String).join(' | ') : typeof type === 'string' ? type : undefined

const detailsOf = (schema: Schema): string[] => {
  const details: string[] = []
  const add = (label: string, keyword: string) => {
    if (schema[keyword] !== undefined) {
      details.push(`${label}${json(schema[keyword])}`)
    }
  }
  if (typeof schema.format === 'string') {
    details.push(schema.format)
  }
  if (Array.isArray(schema.enum)) {
    details.push(`one of ${schema.enum.map(json).join(', ')}`)
  }
  add('const ', 'const')
  add('default ', 'default')
  add('≥ ', 'minimum')
  add('> ', 'exclusiveMinimum')
  add('≤ ', 'maximum')
  add('< ', 'exclusiveMaximum')
  add('multiple of ', 'multipleOf')
  add('min length ', 'minLength')
  add('max length ', 'maxLength')
  add('pattern ', 'pattern')
  add('min items ', 'minItems')
  add('max items ', 'maxItems')
  if (schema.uniqueItems === true) {
    details.push('unique items')
  }
  if (schema.readOnly === true) {
    details.push('read-only')
  }
  if (schema.writeOnly === true) {
    details.push('write-only')
  }
  return details
}

/** Whether a node is a plain type with nothing to fold out, so an array of it reads as `number[]`. */
const isPlain = (node: SchemaNode): boolean =>
  !node.reference && !node.properties.length && !node.items && !node.combinators.length && !node.details.length && !node.description

const describe = (document: unknown, value: unknown, documentId: string | undefined, path: Set<string>, depth: number): SchemaNode => {
  // `true`/`false` are valid schemas: anything, nothing.
  if (typeof value === 'boolean') {
    return { type: value ? 'any' : 'never', details: [], deprecated: false, properties: [], combinators: [] }
  }
  const schema = isSchema(value) ? value : {}
  const node: SchemaNode = {
    type: typeName(schema.type),
    title: typeof schema.title === 'string' ? schema.title : undefined,
    description: typeof schema.description === 'string' ? schema.description : undefined,
    details: detailsOf(schema),
    deprecated: schema.deprecated === true,
    properties: [],
    combinators: [],
  }
  if (depth > MAX_DEPTH) {
    return node
  }

  if (isReference(schema)) {
    const ref = schema.$ref
    const component = componentOf(ref)
    const resolution = resolveRef(document, ref)
    node.reference = {
      ref,
      name: component?.group === 'schemas' ? component.name : undefined,
      anchor: component?.group === 'schemas' && documentId && resolution.ok ? componentAnchor(documentId, 'schemas', component.name) : undefined,
      unresolved: resolution.ok ? undefined : resolution.reason,
    }
    if (resolution.ok && !path.has(ref)) {
      node.target = describe(document, resolution.value, documentId, new Set(path).add(ref), depth + 1)
    }
    return node
  }

  if (isSchema(schema.properties)) {
    const required = new Set(Array.isArray(schema.required) ? schema.required : [])
    node.type ??= 'object'
    node.properties = Object.entries(schema.properties).map(([name, property]) => ({
      name,
      required: required.has(name),
      node: describe(document, property, documentId, path, depth + 1),
    }))
  }

  if (schema.items !== undefined && (node.type === 'array' || node.type === undefined)) {
    const items = describe(document, schema.items, documentId, path, depth + 1)
    node.type = isPlain(items) && items.type ? `${items.type}[]` : 'array'
    if (!isPlain(items) || !items.type) {
      node.items = items
    }
  }

  for (const keyword of COMBINATORS) {
    if (Array.isArray(schema[keyword])) {
      node.combinators.push({
        keyword,
        options: (schema[keyword] as unknown[]).map((option) => describe(document, option, documentId, path, depth + 1)),
      })
    }
  }
  return node
}

/**
 * Describes a schema for the view: its type, details, properties (with their required flags), array items,
 * `oneOf`/`anyOf`/`allOf` options and references. A reference into `#/components/schemas` links to that
 * component's section when `documentId` is known and the reference resolves; one that does not resolve is marked
 * unresolved, never dropped. A reference already being described further up is not expanded again, so recursive
 * schemas end.
 *
 * @example
 * describeSchema(document, { type: 'array', items: { type: 'number' } }).type // 'number[]'
 */
export const describeSchema = (document: unknown, schema: unknown, documentId?: string): SchemaNode =>
  describe(document, schema, documentId, new Set(), 0)

/** Whether a node has anything to show beneath its one-line summary. */
export const hasBody = (node: SchemaNode): boolean =>
  !!node.target || node.properties.length > 0 || !!node.items || node.combinators.length > 0

/** How a combinator reads: "One of", "Any of", "All of". */
export const combinatorLabel = (keyword: SchemaCombinator['keyword']): string =>
  keyword === 'oneOf' ? 'One of' : keyword === 'anyOf' ? 'Any of' : 'All of'
