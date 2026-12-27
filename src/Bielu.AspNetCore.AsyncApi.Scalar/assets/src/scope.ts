import type { DocumentRef } from './types'

/** Which document a console is shown for. */
export type ConsoleScope = {
  visible: boolean
  /** The document to show, by the console's own name for it; `null` for all of them. */
  documentName: string | null
}

const absolute = (url: string): string => {
  try {
    return new URL(url, typeof document === 'undefined' ? undefined : document.baseURI).href
  } catch {
    return url
  }
}
const sameDocument = (a: DocumentRef, b: DocumentRef): boolean =>
  a.name === b.name || (!!a.url && !!b.url && absolute(a.url) === absolute(b.url))

/**
 * Decides whether a console belongs in the document Scalar is showing: only where that document has something for it
 * (a hub, a service, a broker channel), so never in an OpenAPI or Arazzo one.
 *
 * The exception is a console configured with documents that aren't on the page at all: it has no document of its own to
 * be in, so it shows everywhere rather than nowhere. So does one whose page is unknown, as when Scalar loads it from
 * `pluginUrls`: its documents may be on the page under other names.
 *
 * @param slug The document Scalar is showing; `null` outside a plugin view, where the console stands on its own.
 * @param documents The documents that have something for the console.
 * @param pageDocuments The documents on the page; empty when unknown.
 */
export function consoleScope(slug: string | null, documents: DocumentRef[], pageDocuments: DocumentRef[] = []): ConsoleScope {
  if (!slug) {
    return { visible: true, documentName: null }
  }
  const shown = pageDocuments.find((candidate) => candidate.name === slug) ?? { name: slug }
  const match = documents.find((candidate) => sameDocument(candidate, shown))
  if (match) {
    return { visible: true, documentName: match.name }
  }
  const offPage = documents.length > 0 && !documents.some((candidate) => pageDocuments.some((entry) => sameDocument(candidate, entry)))
  return { visible: offPage, documentName: null }
}

/** Per plugin, the slugs of the documents its console is shown in. */
const shownIn = new Map<string, Set<string>>()

/**
 * Hides a console's section and sidebar entry in every document it hasn't been shown in with
 * {@link showConsole}. Scalar adds both to all documents and lets a plugin say nothing about it; what it does give is
 * the same `{slug}/plugin-view/{plugin}/…` id on the two of them.
 */
export function hideConsoleByDefault(pluginName: string): void {
  if (typeof document === 'undefined') {
    return
  }
  const styleId = `${pluginName}-visibility`
  const style = document.getElementById(styleId) ?? document.head.appendChild(Object.assign(document.createElement('style'), { id: styleId }))
  const quote = (value: string) => `"${value.replace(/["\\]/g, '\\$&')}"`
  const rule = (attribute: string) =>
    `[${attribute}*=${quote(`/plugin-view/${pluginName}/`)}]` + [...(shownIn.get(pluginName) ?? [])].map((slug) => `:not([${attribute}^=${quote(`${slug}/plugin-view/`)}])`).join('')
  style.textContent = `${rule('data-sidebar-id')},${rule('id')}{display:none!important}`
}

/** Shows (or hides) a console in one document. */
export function showConsole(pluginName: string, slug: string, visible: boolean): void {
  const slugs = shownIn.get(pluginName) ?? new Set<string>()
  shownIn.set(pluginName, slugs)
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

/**
 * Scopes a mounted console to the document it is in, and shows or hides it there.
 * Without `documents` (they failed to load, or there are none to look in) it is shown, to say so.
 */
export function scopeConsole(pluginName: string, element: Element | null | undefined, documents: DocumentRef[] | undefined, pageDocuments?: DocumentRef[]): ConsoleScope {
  const slug = documentSlugOf(element)
  const scope = documents ? consoleScope(slug, documents, pageDocuments) : { visible: true, documentName: null }
  if (slug) {
    showConsole(pluginName, slug, scope.visible)
  }
  return scope
}
