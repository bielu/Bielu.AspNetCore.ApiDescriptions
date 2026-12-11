import { componentsSectionId } from './navigation'
import { componentOf, type ParamStructure } from './resolve'
import type { PluginNavigationEntry } from '../types'

/**
 * The id of a component's section on the components page: `<documentId>/components/<group>/<name>`, under the
 * components sidebar entry (`<documentId>/components`).
 */
export const componentAnchor = (documentId: string, group: string, name: string): string =>
  `${documentId}/components/${group}/${name}`

/**
 * The anchor a reference links to: its component's section, when it is an internal reference straight into a
 * component map and the document id is known; otherwise `undefined` (the reference shows as code).
 */
export const refAnchor = (ref: string | undefined, documentId: string | undefined): string | undefined => {
  const component = ref ? componentOf(ref) : undefined
  return component && documentId ? componentAnchor(documentId, component.group, component.name) : undefined
}

const COMPONENTS_SUFFIX = '/components'

/**
 * The document id Scalar prefixed the sidebar entries with. The content component is not given it, but the
 * components entry is exactly `<documentId>/components`, and it exists whenever a reference into the components
 * can resolve. `undefined` when the document has no components.
 */
export const documentIdFrom = (navigation: PluginNavigationEntry[]): string | undefined => {
  const id = componentsSectionId(navigation)
  return id?.endsWith(COMPONENTS_SUFFIX) ? id.slice(0, -COMPONENTS_SUFFIX.length) : undefined
}

/** What a method's `paramStructure` means for a call. */
export const paramStructureText = (structure: ParamStructure): string =>
  structure === 'by-name'
    ? 'Params are sent by name, as the properties of one object.'
    : structure === 'by-position'
      ? 'Params are sent by position, as an array in the order listed.'
      : 'Params can be sent by name (an object) or by position (an array in the order listed).'

/** A value as indented JSON, for code blocks. `undefined` (no value) reads as an empty string. */
export const formatJson = (value: unknown): string => {
  const text = JSON.stringify(value, null, 2)
  return text === undefined ? '' : text
}

/** A value on one line: strings as they are, anything else as JSON. */
export const formatInline = (value: unknown): string =>
  typeof value === 'string' ? value : (JSON.stringify(value) ?? String(value))

/**
 * The Specification Extensions (`x-*` fields) of an object, in document order. Scalar adds its own `x-scalar-*`
 * fields to loaded documents; those are Scalar's bookkeeping, not the author's, so they are left out.
 */
export const extensionsOf = (value: unknown): [string, unknown][] =>
  value && typeof value === 'object' && !Array.isArray(value)
    ? Object.entries(value).filter(([key]) => key.startsWith('x-') && !key.startsWith('x-scalar-'))
    : []
