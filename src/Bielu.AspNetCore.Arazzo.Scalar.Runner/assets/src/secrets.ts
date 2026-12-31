import { resolveLocalRef } from '@bielu/scalar-arazzo/helpers/extensions'

export const HIDDEN = '••••••'

const isObject = (value: unknown): value is Record<string, unknown> => !!value && typeof value === 'object' && !Array.isArray(value)

/** The passwords in a value, by what its schema says, however deep in objects and lists they are. */
export const passwordsIn = (document: unknown, schema: unknown, value: unknown, seen: unknown[] = []): string[] => {
  const resolved = resolveLocalRef(document, schema)
  // Schemas of the same value (`allOf` and the like) may refer to each other in a circle.
  if (!isObject(resolved) || value === undefined || value === null || seen.includes(resolved)) {
    return []
  }
  const same = [resolved.allOf, resolved.anyOf, resolved.oneOf]
    .flatMap((schemas) => (Array.isArray(schemas) ? schemas : []))
    .flatMap((part) => passwordsIn(document, part, value, [...seen, resolved]))
  if (typeof value === 'string') {
    return resolved.format === 'password' ? [value, ...same] : same
  }
  if (Array.isArray(value)) {
    const first = Array.isArray(resolved.prefixItems) ? resolved.prefixItems : []
    return [...same, ...value.flatMap((item, index) => passwordsIn(document, first[index] ?? resolved.items, item))]
  }
  if (!isObject(value)) {
    return same
  }
  const properties = isObject(resolved.properties) ? resolved.properties : {}
  return [
    ...same,
    ...Object.entries(value).flatMap(([key, item]) =>
      passwordsIn(document, Object.prototype.hasOwnProperty.call(properties, key) ? properties[key] : resolved.additionalProperties, item),
    ),
  ]
}

/** A password as it is, and as it is written inside JSON and in a URL. For XML see `patternOf`. */
const formsOf = (secret: string): string[] => {
  const forms = [secret, JSON.stringify(secret).slice(1, -1)]
  try {
    return [...forms, encodeURIComponent(secret)]
  } catch {
    // Half of a surrogate pair cannot be in a URL.
    return forms
  }
}

/** The characters XML may have an escape for, and its name. */
const XML_ESCAPES: Record<string, string | undefined> = { '&': 'amp', '<': 'lt', '>': 'gt', '"': 'quot', "'": 'apos', '\t': undefined, '\n': undefined, '\r': undefined }

/** A pattern for a text as it is, and as it may be written inside XML: which characters are escaped there, and how, is up to the writer. */
const patternOf = (text: string): string =>
  text.replace(/[\\^$.*+?()[\]{}|/]/g, '\\$&').replace(/[&<>"'\t\n\r]/g, (character) => {
    const code = character.charCodeAt(0)
    const hex = code.toString(16).replace(/[a-f]/g, (digit) => `[${digit}${digit.toUpperCase()}]`)
    const name = XML_ESCAPES[character]
    // The escapes first: one starts with the character itself.
    return `(?:${name ? `&${name};|` : ''}&#0*${code};|&#[xX]0*${hex};|${character})`
  })

/** One that is shorter is only hidden where it stands by itself: hiding every `1` would garble the text, and give it away. */
const HIDDEN_ANYWHERE = 4

/** A text without the passwords, which may be only part of it: an expression can fill one in anywhere. */
export const maskText = (text: string, secrets: string[]): string => {
  const forms = [...new Set(secrets.filter(Boolean).flatMap(formsOf))]
    // One may be the beginning of another.
    .sort((a, b) => b.length - a.length)
    .map((form) => {
      const literal = patternOf(form)
      return form.length < HIDDEN_ANYWHERE ? `(?<![\\p{L}\\p{N}])${literal}(?![\\p{L}\\p{N}])` : literal
    })
  return forms.length ? text.replace(new RegExp(forms.join('|'), 'gu'), HIDDEN) : text
}

/**
 * A value without the passwords, the credentials of an Authorization header and the cookies, one of which may be a session. Passwords are found by their value
 * alone: a request may send one under any name, and an answer repeat it.
 */
export const maskValue = (value: unknown, secrets: string[], key?: string): unknown => {
  if (typeof value === 'string') {
    if (key?.toLowerCase() === 'cookie') {
      return HIDDEN
    }
    return key?.toLowerCase() === 'authorization' ? value.replace(/^(\S+\s+)?.+$/s, `$1${HIDDEN}`) : maskText(value, secrets)
  }
  if (typeof value === 'number') {
    // In a payload written as text, a password of digits becomes a number.
    return secrets.includes(String(value)) ? HIDDEN : value
  }
  if (Array.isArray(value)) {
    return value.map((item) => maskValue(item, secrets, key))
  }
  return isObject(value) ? Object.fromEntries(Object.entries(value).map(([name, item]) => [name, maskValue(item, secrets, name)])) : value
}

const holdsSecret = (text: string, secrets: string[]): boolean => maskText(text, secrets) !== text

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
export const maskUrl = (url: string, secrets: string[], names: string[] = []): string => {
  const [, origin = '', base, query] = /^([a-z][a-z\d+.-]*:\/\/[^/?]*)?([^?]*)(?:\?(.*))?$/is.exec(url)!
  const path = base!
    .split('/')
    // A list is written with commas; one that is part of a value is encoded.
    .map((segment) => segment.split(',').map((text) => (holdsSecret(decoded(text), secrets) ? HIDDEN : text)).join(','))
    .join('/')
  if (!query) {
    return origin + path
  }
  const pairs = query.split('&').map((pair) => {
    const [name, value] = [...new URLSearchParams(pair)][0] ?? ['', '']
    return names.includes(name) || holdsSecret(value, secrets) ? `${pair.split('=')[0]}=${HIDDEN}` : pair
  })
  return `${origin}${path}?${pairs.join('&')}`
}
