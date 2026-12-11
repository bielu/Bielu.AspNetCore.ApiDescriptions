import type { ComponentGroup } from './components'
import type { MethodSection } from './navigation'
import { resolveMethod, type OpenRpcTag } from './resolve'

/**
 * The page's search. Scalar's own search (the `/` or ⌘K dialog) cannot list a plugin document's entries:
 * `@scalar/api-reference` 1.80.0 indexes only its own OpenAPI and AsyncAPI entry types, retypes every plugin
 * entry as `plugin`, and gives document types no search hook. So the page filters itself, as the Arazzo view
 * does, from a box at its top.
 */

/** One thing the filter can find: a method, or a component. */
export type SearchEntry = {
  /** The id of its section: the method's sidebar entry, or the component's anchor. */
  id: string
  kind: 'method' | 'component'
  /** The method's name, or the component's. */
  name: string
  /** The component's group (`schemas`, …). */
  group?: string
  /** What the terms are matched against, lower-cased. */
  text: string
}

/** What a filter leaves on screen. */
export type SearchFilter = {
  /** The ids of the sections to show. */
  ids: Set<string>
  matchingMethods: number
  totalMethods: number
  matchingComponents: number
  totalComponents: number
}

const join = (fields: (string | undefined)[]): string => fields.filter(Boolean).join('\n').toLowerCase()

/**
 * The entries a reader can search: each method by its name, summary and tag names, and each component by its
 * group, the group's heading and its name. A method listed through `$ref` is found by the name it resolves to (the
 * one its heading shows) and by the reference's own name, and tags reached through a `$ref` by the tag they
 * resolve to.
 * Method entries are paired with their sections as the page pairs them (`toMethodSections`).
 */
export const searchEntries = (
  document: unknown,
  methods: MethodSection[],
  entries: unknown[],
  groups: ComponentGroup[],
): SearchEntry[] => [
  ...methods.map((section, index): SearchEntry => {
    const resolution = resolveMethod(document, entries[index])
    const method = resolution.ok ? resolution.value : undefined
    const tags = (method?.tags ?? []).flatMap((tag) => (tag.ok ? [(tag.value as OpenRpcTag).name] : []))
    return {
      id: section.id,
      kind: 'method',
      name: section.method.name,
      text: join([
        section.method.name,
        method?.name !== section.method.name ? method?.name : undefined,
        method?.summary ?? section.method.summary,
        ...tags,
      ]),
    }
  }),
  ...groups.flatMap((group) =>
    group.items.map(
      (item): SearchEntry => ({
        id: item.anchor,
        kind: 'component',
        name: item.name,
        group: group.group,
        text: join([group.group, group.title, item.name]),
      }),
    ),
  ),
]

/** The query split into lower-case terms; every term has to appear for a match. */
export const searchTerms = (query: string): string[] => query.toLowerCase().split(/\s+/).filter(Boolean)

/**
 * Filters the entries by a free-text query; `undefined` for an empty query (show everything). An entry stays when
 * every term appears in its text, so `schemas user` finds the `User` schema and `calculator divide` the divide
 * method tagged `calculator`.
 */
export const filterEntries = (entries: SearchEntry[], query: string): SearchFilter | undefined => {
  const terms = searchTerms(query)
  if (terms.length === 0) {
    return undefined
  }
  const filter: SearchFilter = { ids: new Set(), matchingMethods: 0, totalMethods: 0, matchingComponents: 0, totalComponents: 0 }
  for (const entry of entries) {
    const matches = terms.every((term) => entry.text.includes(term))
    if (entry.kind === 'method') {
      filter.totalMethods++
      filter.matchingMethods += matches ? 1 : 0
    } else {
      filter.totalComponents++
      filter.matchingComponents += matches ? 1 : 0
    }
    if (matches) {
      filter.ids.add(entry.id)
    }
  }
  return filter
}

/** "2 of 5 methods, 1 of 12 components": what the filter leaves, for the line next to the box. */
export const filterSummary = (filter: SearchFilter): string => {
  const part = (matching: number, total: number, noun: string) => `${matching} of ${total} ${total === 1 ? noun : `${noun}s`}`
  return [
    part(filter.matchingMethods, filter.totalMethods, 'method'),
    ...(filter.totalComponents ? [part(filter.matchingComponents, filter.totalComponents, 'component')] : []),
  ].join(', ')
}
