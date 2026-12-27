import { scalarSlugify } from './discovery'

/** The plugin view for buttons in the header of an AsyncAPI operation, from scalar/scalar#11558. Older versions of Scalar ignore it. */
export const OPERATION_ACTIONS_VIEW = 'asyncapi.operation.actions'

/** Identifies an operation across the page: its document's slug and its own. */
export const operationKey = (documentSlug: string, operationId: string): string => `${documentSlug}/${scalarSlugify(operationId)}`

/** The {@link operationKey} of the AsyncAPI operation with this navigation entry id; `null` when it isn't one. */
export function operationKeyOf(entryId: string | null | undefined): string | null {
  const [, slug, operation] = /^([^/]+)\/(?:.+\/)?operation\/([^/]+)$/.exec(entryId ?? '') ?? []
  return slug && operation ? `${slug}/${operation}` : null
}
