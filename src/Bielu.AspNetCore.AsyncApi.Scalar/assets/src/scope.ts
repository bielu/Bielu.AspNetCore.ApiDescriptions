import { sameAuthName } from './auth'
import { resolveDocUrl } from './documents'
import type { DocumentRef, FailedDocument } from './types'

/** Which document a console is shown for. */
export type ConsoleScope = {
  visible: boolean
  /** The documents to show, by the console's own names for them, the one it is in first; `null` for all of them. */
  documentNames: string[] | null
}

/** By their URLs when both have one: two documents may go by one name, and one document by two. */
const sameDocument = (a: DocumentRef, b: DocumentRef): boolean =>
  a.url && b.url ? resolveDocUrl(a.url) === resolveDocUrl(b.url) : a.name === b.name

/**
 * Decides whether a console belongs in the document Scalar is showing: only where that document has something for it
 * (a hub, a service, a broker channel), so never in an OpenAPI or Arazzo one.
 *
 * Documents configured for the console that aren't on the page have no place of their own. They are offered along with
 * the document the console is in, and when it has none on the page at all, it shows everywhere rather than nowhere. So
 * does one whose page is unknown, as when Scalar loads it from `pluginUrls`: its documents may be on the page under
 * other names.
 *
 * @param slug The document Scalar is showing; `null` outside a plugin view, where the console stands on its own.
 * @param documents The documents that have something for the console.
 * @param pageDocuments The documents on the page; empty when unknown.
 */
export function consoleScope(slug: string | null, documents: DocumentRef[], pageDocuments: DocumentRef[] = []): ConsoleScope {
  if (!slug) {
    return { visible: true, documentNames: null }
  }
  const shown = pageDocuments.find((candidate) => candidate.name === slug) ?? { name: slug }
  const matches = documents.filter((candidate) => sameDocument(candidate, shown))
  const offPage = documents.filter((candidate) => !pageDocuments.some((entry) => sameDocument(candidate, entry)))
  if (matches.length > 0) {
    // On an unknown page, "not on it" says nothing.
    return { visible: true, documentNames: [...matches, ...(pageDocuments.length > 0 ? offPage : [])].map(({ name }) => name) }
  }
  return documents.length > 0 && offPage.length === documents.length ? { visible: true, documentNames: null } : { visible: false, documentNames: [] }
}

/**
 * The name Scalar keeps a document's credentials under: the slug of the same document on the page, whatever the
 * console calls it. `undefined` when the console's name for it is another document's slug, whose credentials are not
 * for this one.
 */
export function authDocumentName(name: string, documents: DocumentRef[], pageDocuments: DocumentRef[] = [], slug: string | null = null): string | undefined {
  const configured = documents.find((candidate) => candidate.name === name) ?? { name }
  const onPage = pageDocuments.filter((entry) => sameDocument(configured, entry))
  if (onPage.length > 0) {
    return (onPage.find((entry) => entry.name === slug) ?? onPage[0]!).name
  }
  return pageDocuments.some((entry) => sameAuthName(entry.name, name)) ? undefined : name
}

/**
 * Per Scalar reference on the page, a number to tell them apart in the stylesheet; per plugin, the documents each
 * reference shows its console in. A console outside any reference goes by the reference `null`.
 */
const references = new Map<Element | null, number>([[null, 0]])
const shownIn = new Map<string, Map<Element | null, Set<string>>>()

const REFERENCE_ATTRIBUTE = 'data-bielu-reference'
let nextReference = 1

/** The element of the Scalar reference `element` is in: the one around both its sidebar and its content. */
const referenceOf = (element: Element | null | undefined): Element | null => {
  const reference = element?.closest('.scalar-api-reference') ?? null
  if (reference && !references.has(reference)) {
    references.set(reference, nextReference)
    reference.setAttribute(REFERENCE_ATTRIBUTE, String(nextReference++))
  }
  return reference
}

/** Forgets the references that are gone, and what was shown in them. */
const forgetRemoved = () => {
  for (const reference of [...references.keys()]) {
    if (reference && !reference.isConnected) {
      references.delete(reference)
      shownIn.forEach((shown) => shown.delete(reference))
    }
  }
}

/**
 * Hides a console's section and sidebar entry in every document it hasn't been shown in with
 * {@link showConsole}. Scalar adds both to all documents and lets a plugin say nothing about it; what it does give is
 * the same `{slug}/plugin-view/{plugin}/…` id on the two of them.
 */
export function hideConsoleByDefault(pluginName: string): void {
  if (typeof document === 'undefined') {
    return
  }
  forgetRemoved()
  const styleId = `${pluginName}-visibility`
  const style = document.getElementById(styleId) ?? document.head.appendChild(Object.assign(document.createElement('style'), { id: styleId }))
  const quote = (value: string) => `"${value.replace(/["\\]/g, '\\$&')}"`
  const shown = [...(shownIn.get(pluginName) ?? [])].flatMap(([reference, slugs]) => [...slugs].map((slug) => ({ reference, slug })))
  const rule = (attribute: string) =>
    `[${attribute}*=${quote(`/plugin-view/${pluginName}/`)}]` +
    shown
      .map(({ reference, slug }) => `:not(${reference ? `[${REFERENCE_ATTRIBUTE}="${references.get(reference)}"] ` : ''}[${attribute}^=${quote(`${slug}/plugin-view/`)}])`)
      .join('')
  style.textContent = `${rule('data-sidebar-id')},${rule('id')}{display:none!important}`
}

/** Shows (or hides) a console in one document of the Scalar reference `element` is in. */
export function showConsole(pluginName: string, slug: string, visible: boolean, element?: Element | null): void {
  const reference = referenceOf(element)
  const shown = shownIn.get(pluginName) ?? new Map<Element | null, Set<string>>()
  shownIn.set(pluginName, shown)
  const slugs = shown.get(reference) ?? new Set<string>()
  shown.set(reference, slugs)
  if (visible) {
    slugs.add(slug)
  } else {
    slugs.delete(slug)
  }
  hideConsoleByDefault(pluginName)
}

/** The slug of the document whose plugin view `element` is in; `null` when it is in none. */
export function documentSlugOf(element: Element | null | undefined): string | null {
  return element?.closest('[id*="/plugin-view/"]')?.id.split('/plugin-view/')[0] || null
}

/** What a console found out about its documents. */
export type ConsoleDocuments = {
  /** The documents it was given or discovered. */
  documents: DocumentRef[]
  /** The names of those with something for it. */
  found: string[]
  /** Those it couldn't load: it stays visible for them, to say so. */
  failed: FailedDocument[]
  pageDocuments?: DocumentRef[]
}

/**
 * Scopes a mounted console to the document it is in, and shows or hides it there.
 * Without documents (loading them went wrong, or there are none to look in) it is shown, to say so.
 */
export function scopeConsole(pluginName: string, element: Element | null | undefined, about?: ConsoleDocuments): ConsoleScope & { failures: FailedDocument[] } {
  const slug = documentSlugOf(element)
  const { documents = [], found = [], failed = [], pageDocuments } = about ?? {}
  const relevant = new Set([...found, ...failed.map(({ name }) => name)])
  const scope: ConsoleScope =
    documents.length > 0
      ? consoleScope(slug, documents.filter(({ name }) => relevant.has(name)), pageDocuments)
      : { visible: true, documentNames: null }
  if (slug) {
    showConsole(pluginName, slug, scope.visible, element)
  }
  return { ...scope, failures: failed.filter(({ name }) => !scope.documentNames || scope.documentNames.includes(name)) }
}
