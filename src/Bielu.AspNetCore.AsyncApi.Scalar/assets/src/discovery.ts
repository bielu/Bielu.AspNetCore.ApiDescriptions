import type { DiscoveryOptions, DocumentRef } from './types'

/**
 * Minimal replica of Scalar's `slugify` (`@scalar/helpers/string/slugify`), without a hard dependency on it.
 */
function scalarSlugify(v: string): string {
  return v
    .slice(0, 255)
    .trim()
    .normalize('NFC')
    .toLowerCase()
    .replace(/[^\p{L}\p{M}\p{N}\s_-]/gu, '') // strip chars that aren't letters/marks/digits/spaces/–
    .replace(/[\s_-]+/g, '-') // collapse runs of whitespace/underscores/hyphens
    .replace(/^-+|-+$/g, '') // trim leading/trailing hyphens
}

/** Replica of Scalar's `slugger`: a slug seen before gets a number. */
function scalarSlugger(): (value: string) => string {
  const seen = new Map<string, number>()
  return (value) => {
    const base = scalarSlugify(value)
    const count = seen.get(base)
    seen.set(base, count === undefined ? 0 : count + 1)
    return count === undefined ? base : `${base}-${count + 1}`
  }
}

const text = (value: unknown): string | undefined => (typeof value === 'string' && value ? value : undefined)

/**
 * Derives candidate documents straight from the Scalar configuration's `sources` (or its top-level
 * `url`/`content`). Scalar already knows every document, so a console does not need them
 * declared a second time — non-AsyncAPI sources are filtered out later.
 *
 * The `name` on each ref is the slug Scalar gives the document (`normalizeConfigurations`), which its
 * workspace, its auth store and the ids on the page go by. Hence one ref per source, in order, even
 * for one whose content can't be read here or whose URL is there twice: they count for the slugs.
 */
export function documentsFromScalarConfig(config: Record<string, any> | undefined): DocumentRef[] {
  if (!config) {
    return []
  }
  const { sources, ...shared } = config
  const slug = scalarSlugger()
  return (Array.isArray(sources) ? sources.map((source) => ({ ...shared, ...source })) : [config])
    .map((source) => ({ ...source, url: text(source.url ?? source.spec?.url)?.trim(), content: source.content ?? source.spec?.content }))
    .filter(({ url, content }) => url || content)
    .map((source, index) => {
      const [title, given] = [text(source.title), text(source.slug)]
      const name = title ? given || slug(title) : given ? slug(given) : `api-${index + 1}`
      return {
        name,
        discovered: true,
        // Scalar shows the content when a source has both.
        ...(source.content ? (typeof source.content === 'object' ? { doc: source.content as Record<string, any> } : {}) : { url: source.url }),
      }
    })
}

/**
 * Type guard: a non-empty array of well-formed `DocumentRef`s (each with a `name` and a `url` or `doc`).
 *
 * `doc` is checked to be a non-array object, not merely non-null: `DocumentRef.doc` is typed
 * `Record<string, any>`, so admitting `doc: 1` would hand downstream code a value the type says it
 * cannot receive. That matters because this guard is the only validation applied to untrusted input —
 * the base64 payload the .NET Aspire packages put on the plugin module's URL.
 */
export function isDocumentRefArray(value: unknown): value is DocumentRef[] {
  // `null` is treated as absent rather than as a malformed value, so a JSON payload that spells an
  // omitted field as `null` is still accepted.
  const isPresent = (field: unknown): boolean => field !== undefined && field !== null
  const isDocumentObject = (doc: unknown): doc is Record<string, any> =>
    typeof doc === 'object' && doc !== null && !Array.isArray(doc)

  return (
    Array.isArray(value) &&
    value.length > 0 &&
    value.every((entry): entry is DocumentRef => {
      if (entry === null || typeof entry !== 'object') {
        return false
      }

      const { name, url, doc } = entry as DocumentRef
      if (typeof name !== 'string') {
        return false
      }

      // Every source that is present is validated on its own. Checking them with `||` would let a
      // valid `url` short-circuit the `doc` check, admitting `{ url: 'ok', doc: 1 }` — and `doc` is
      // the field consumers reach for first.
      const hasUrl = isPresent(url)
      const hasDoc = isPresent(doc)
      if (hasUrl && typeof url !== 'string') {
        return false
      }
      if (hasDoc && !isDocumentObject(doc)) {
        return false
      }

      // At least one usable source. Carrying both is legal, not an error: `loadAsyncApiDocuments`
      // prefers `doc` and only fetches `url` when `doc` is absent.
      return hasUrl || hasDoc
    })
  )
}

/**
 * Resolves the documents to scan, in decreasing priority:
 *  - an explicit override (`documents` prop);
 *  - a plugin config embedded inline on the Scalar config under `discovery.configKey`;
 *  - a `window[discovery.globalName]` global (injected by the .NET package);
 *  - otherwise auto-discovery from the Scalar configuration passed as `options`.
 *
 * The inline-config and global values are untyped input, so they are validated before use and
 * malformed values fall through to the next discovery source.
 */
export function resolveDocuments(
  options: Record<string, any> | undefined,
  discovery: DiscoveryOptions,
  override?: DocumentRef[],
): DocumentRef[] {
  if (override && override.length > 0) {
    return override
  }
  const fromConfig = options?.[discovery.configKey]?.documents
  if (isDocumentRefArray(fromConfig)) {
    return fromConfig
  }
  const injected = (globalThis as any)[discovery.globalName]?.documents
  if (isDocumentRefArray(injected)) {
    return injected
  }
  return documentsFromScalarConfig(options)
}
