import { componentAnchor } from './format'

/**
 * The components page's model: the groups of the document's Components Object, in a reading order, each with its
 * named components and the anchor every reference to one links to.
 */

/** One named component: where it is anchored, and the object as written. */
export type ComponentItem = {
  name: string
  /** `<documentId>/components/<group>/<name>`, the id of its section (see `componentAnchor`). */
  anchor: string
  /** The component as written: an object, or a reference to another component. */
  value: unknown
}

/** One group of components (`schemas`, `contentDescriptors`, …) with its components in document order. */
export type ComponentGroup = {
  group: string
  title: string
  /** The group's section id: `<documentId>/components/<group>`. */
  anchor: string
  items: ComponentItem[]
}

/**
 * The groups the specification defines, in the order the page shows them, with their headings. The Example
 * Pairing group is `examplePairingObjects` in the specification and `examplePairings` in some writers; both read
 * as "Example pairings". `methods` is not in the specification's Components Object, but documents list methods
 * through `#/components/methods/…` references, so its components are shown too.
 */
const KNOWN_GROUPS: Record<string, string> = {
  methods: 'Methods',
  contentDescriptors: 'Content descriptors',
  schemas: 'Schemas',
  errors: 'Errors',
  examples: 'Examples',
  examplePairings: 'Example pairings',
  examplePairingObjects: 'Example pairings',
  links: 'Links',
  tags: 'Tags',
}

const GROUP_ORDER = Object.keys(KNOWN_GROUPS)

const isRecord = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null && !Array.isArray(value)

/**
 * The heading of a group: the specification's name for a known one, the key itself for any other. Only the map's
 * own keys count, so a group named `constructor` or `toString` is titled by its key, not by `Object.prototype`.
 */
export const groupTitle = (group: string): string =>
  Object.prototype.hasOwnProperty.call(KNOWN_GROUPS, group) ? KNOWN_GROUPS[group]! : group

/**
 * The document's component groups, in the specification's order, then any other group in document order. Every
 * group with at least one component is kept, known or not, so nothing a reference can point at goes missing from
 * the page. `x-*` keys of the Components Object are extensions, not groups, and are left out (the page shows
 * them as extensions).
 */
export const componentGroups = (document: unknown, documentId: string): ComponentGroup[] => {
  const components = isRecord(document) && isRecord(document.components) ? document.components : {}
  const groups = Object.keys(components).filter((group) => !group.startsWith('x-') && isRecord(components[group]))
  const ordered = [
    ...GROUP_ORDER.filter((group) => groups.includes(group)),
    ...groups.filter((group) => !GROUP_ORDER.includes(group)),
  ]
  return ordered.flatMap((group) => {
    const items = Object.entries(components[group] as Record<string, unknown>).map(([name, value]) => ({
      name,
      anchor: componentAnchor(documentId, group, name),
      value,
    }))
    return items.length ? [{ group, title: groupTitle(group), anchor: `${documentId}/components/${group}`, items }] : []
  })
}

/** How many components the document has, over every group. */
export const componentCount = (groups: ComponentGroup[]): number => groups.reduce((count, group) => count + group.items.length, 0)
