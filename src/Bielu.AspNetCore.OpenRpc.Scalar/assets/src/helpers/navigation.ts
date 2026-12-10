import type { OpenRpcDocument, PluginNavigationEntry } from '../types'

/** `PluginNavigationEntry.kind` of a method entry. */
export const METHOD_KIND = 'method'

/** `PluginNavigationEntry.kind` of the components entry. */
export const COMPONENTS_KIND = 'components'

/** The sidebar title of the components entry. */
export const COMPONENTS_TITLE = 'Components'

const isRecord = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null && !Array.isArray(value)

/**
 * Whether a parsed document is an OpenRPC document: an `openrpc` version string and a `methods` array, the two
 * fields the specification requires besides `info`.
 */
export const isOpenRpcDocument = (document: Record<string, unknown>): boolean =>
  typeof document.openrpc === 'string' && Array.isArray(document.methods)

/** A method as the sidebar and the page list it: its name (or the name its `$ref` points at) and its summary. */
export type MethodItem = {
  /** The method's name, or for a `$ref` entry the last segment of the reference. */
  name: string
  summary?: string
  /** The reference, when the document lists the method through `$ref`. */
  ref?: string
}

/** The last segment of a JSON reference, unescaped (`#/components/methods/add` → `add`). */
export const refName = (ref: string): string => {
  const segment = ref.slice(ref.lastIndexOf('/') + 1)
  return segment.replace(/~1/g, '/').replace(/~0/g, '~') || ref
}

/**
 * The document's methods, in document order. A method listed through `$ref` is kept, titled by the last segment
 * of its reference, so it is never silently dropped; entries that are neither are skipped.
 */
export const methodsOf = (document: OpenRpcDocument | Record<string, unknown> | undefined): MethodItem[] => {
  const methods = Array.isArray(document?.methods) ? (document.methods as unknown[]) : []
  return methods.flatMap((method): MethodItem[] => {
    if (!isRecord(method)) {
      return []
    }
    if (typeof method.$ref === 'string') {
      return [{ name: refName(method.$ref), ref: method.$ref }]
    }
    if (typeof method.name === 'string' && method.name) {
      return [{ name: method.name, summary: typeof method.summary === 'string' ? method.summary : undefined }]
    }
    return []
  })
}

/** Whether the document has at least one component in any of its component maps. */
export const hasComponents = (document: OpenRpcDocument | Record<string, unknown> | undefined): boolean =>
  isRecord(document?.components) &&
  Object.values(document.components).some((group) => isRecord(group) && Object.keys(group).length > 0)

/**
 * The sidebar entry id of a method. A `$ref` entry also carries its position in the method list: its title is only
 * the reference's last segment, which can match an inline method's name or another reference's, and two sections
 * with one id could not be told apart.
 */
export const methodEntryId = (documentId: string, method: MethodItem, index: number): string =>
  method.ref === undefined ? `${documentId}/method/${method.name}` : `${documentId}/method-ref/${index}/${method.name}`

/** The sidebar entry id of the components page. */
export const componentsEntryId = (documentId: string): string => `${documentId}/components`

/**
 * Builds the sidebar entries: one per method, in document order, then one for the components when there are
 * any. The ids are prefixed with `documentId`, as Scalar requires, so they stay unique when several documents
 * are loaded.
 */
export const traverseOpenRpcDocument = ({
  documentId,
  document,
}: {
  documentId: string
  document: Record<string, unknown>
}): PluginNavigationEntry[] => [
  ...methodsOf(document).map((method, index) => ({
    id: methodEntryId(documentId, method, index),
    title: method.name,
    kind: METHOD_KIND,
  })),
  ...(hasComponents(document) ? [{ id: componentsEntryId(documentId), title: COMPONENTS_TITLE, kind: COMPONENTS_KIND }] : []),
]

/** A method paired with the sidebar entry Scalar scrolls to. */
export type MethodSection = { id: string; method: MethodItem }

/**
 * Pairs the document's methods with the navigation entries Scalar hands back. The content component does not
 * receive `documentId`, so it cannot rebuild the ids itself; both lists come from `methodsOf` over the same
 * document, so they line up by position.
 */
export const toMethodSections = (
  document: OpenRpcDocument | undefined,
  navigation: PluginNavigationEntry[],
): MethodSection[] => {
  const entries = navigation.filter((entry) => entry.kind === METHOD_KIND)
  return methodsOf(document).flatMap((method, index) => {
    const entry = entries[index]
    return entry ? [{ id: entry.id, method }] : []
  })
}

/** The id of the components entry Scalar handed back, if there is one. */
export const componentsSectionId = (navigation: PluginNavigationEntry[]): string | undefined =>
  navigation.find((entry) => entry.kind === COMPONENTS_KIND)?.id
