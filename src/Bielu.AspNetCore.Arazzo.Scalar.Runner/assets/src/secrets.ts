import { resolveLocalRef } from '@bielu/scalar-arazzo/helpers/extensions'

/** A password a run was given: the name of the input or property that holds it, and its text. */
export type Secret = [name: string, value: string]

export const HIDDEN = '••••••'

const isObject = (value: unknown): value is Record<string, unknown> => !!value && typeof value === 'object' && !Array.isArray(value)

/**
 * The passwords in a value, by what its schema says, however deep in objects and lists they are. A password in a list
 * goes by the name of the list.
 */
export const passwordsIn = (document: unknown, schema: unknown, value: unknown, name = '', seen: unknown[] = []): Secret[] => {
  const resolved = resolveLocalRef(document, schema)
  // Schemas of the same value (`allOf` and the like) may refer to each other in a circle.
  if (!isObject(resolved) || value === undefined || value === null || seen.includes(resolved)) {
    return []
  }
  const same = [resolved.allOf, resolved.anyOf, resolved.oneOf]
    .flatMap((schemas) => (Array.isArray(schemas) ? schemas : []))
    .flatMap((part) => passwordsIn(document, part, value, name, [...seen, resolved]))
  if (typeof value === 'string') {
    return resolved.format === 'password' ? [[name, value], ...same] : same
  }
  if (Array.isArray(value)) {
    const first = Array.isArray(resolved.prefixItems) ? resolved.prefixItems : []
    return [...same, ...value.flatMap((item, index) => passwordsIn(document, first[index] ?? resolved.items, item, name))]
  }
  if (!isObject(value)) {
    return same
  }
  const properties = isObject(resolved.properties) ? resolved.properties : {}
  return [
    ...same,
    ...Object.entries(value).flatMap(([key, item]) =>
      passwordsIn(document, Object.prototype.hasOwnProperty.call(properties, key) ? properties[key] : resolved.additionalProperties, item, key),
    ),
  ]
}

/** Whether a text of a URL is one of the passwords, or an object or list written as JSON that holds one. */
const holdsSecret = (text: string, secrets: Secret[]): boolean => {
  const visit = (item: unknown): boolean =>
    typeof item === 'string'
      ? item !== '' && secrets.some(([, value]) => value === item)
      : !!item && typeof item === 'object' && Object.values(item).some(visit)
  if (visit(text)) {
    return true
  }
  try {
    return /^[[{]/.test(text) && visit(JSON.parse(text))
  } catch {
    return false
  }
}

const decoded = (text: string): string => {
  try {
    return decodeURIComponent(text)
  } catch {
    return text
  }
}

/**
 * A URL without the passwords in its path and query, and without the query parameters named in `names`. Passwords are
 * found by their value alone: a parameter may have any name, and a segment of a path has none.
 */
export const maskUrl = (url: string, secrets: Secret[], names: string[] = []): string => {
  const [, base, query] = /^([^?]*)(?:\?(.*))?$/s.exec(url)!
  const path = base!
    .split('/')
    // A list is written with commas; one that is part of a value is encoded.
    .map((segment) => segment.split(',').map((text) => (holdsSecret(decoded(text), secrets) ? HIDDEN : text)).join(','))
    .join('/')
  if (!query) {
    return path
  }
  const pairs = query.split('&').map((pair) => {
    const [name, value] = [...new URLSearchParams(pair)][0] ?? ['', '']
    return names.includes(name) || holdsSecret(value, secrets) ? `${pair.split('=')[0]}=${HIDDEN}` : pair
  })
  return `${path}?${pairs.join('&')}`
}
