import { evaluateXPath, evaluateXPathToBoolean, evaluateXPathToNodes } from 'fontoxpath'

/**
 * XPath 3.1, Arazzo's default, over values that are XML text: a response, a message, a payload. The browser's own
 * `document.evaluate` only knows 1.0. An older version a document names is read as 3.1 as well.
 */

/** Where browsers put the `parsererror` they answer with: Chromium and WebKit, and Firefox. XML may have one of its own. */
const ERROR_NAMESPACES = ['http://www.w3.org/1999/xhtml', 'http://www.mozilla.org/newlayout/xml/parsererror.xml']

const parse = (value: unknown): Document => {
  const text = typeof value === 'string' ? value.trim() : ''
  const document = text ? new DOMParser().parseFromString(text, 'application/xml') : undefined
  // A browser answers with a document that says what is wrong, rather than throwing.
  if (!document?.documentElement || [...document.getElementsByTagName('parsererror')].some((element) => ERROR_NAMESPACES.includes(element.namespaceURI ?? ''))) {
    throw new Error('An XPath expression needs XML, which this is not')
  }
  return document
}

/** The namespace a prefix stands for: Arazzo has nowhere to say it, so what the XML itself says counts. */
const namespacesOf = (document: Document) => {
  const found = new Map<string, string>()
  for (const element of [...document.getElementsByTagName('*')]) {
    for (const { name, value } of [...element.attributes]) {
      if (name.startsWith('xmlns:') && !found.has(name.slice(6))) {
        found.set(name.slice(6), value)
      }
    }
  }
  return { namespaceResolver: (prefix: string | null) => found.get(prefix ?? '') ?? null }
}

/** Whether an expression holds: XPath's effective boolean value, so a node there is, a text, or a number but zero. */
export const matchesXPath = (expression: string, value: unknown): boolean => {
  const document = parse(value)
  return evaluateXPathToBoolean(expression, document, null, null, namespacesOf(document))
}

/** An attribute or an element with only text as that text, any other element as XML. */
const valueOf = (item: unknown): unknown => {
  const node = item as Node | null
  if (typeof node !== 'object' || node === null || node.nodeType === undefined) {
    return item
  }
  return (node as Element).firstElementChild ? new XMLSerializer().serializeToString(node) : (node.textContent ?? (node as Attr).value)
}

/** What an expression selects: the only item, or all of them when there are more. */
export const selectXPath = (expression: string, value: unknown): unknown => {
  const document = parse(value)
  const items = (evaluateXPath(expression, document, null, null, evaluateXPath.ALL_RESULTS_TYPE, namespacesOf(document)) as unknown[]).map(valueOf)
  return items.length > 1 ? items : items[0]
}

const DECLARATION = /^\s*<\?xml\s[^?]*\?>\s*/

/** The XML with the text of what an expression selects replaced. `undefined` when that is nothing. */
export const replaceXPath = (expression: string, value: unknown, text: string): string | undefined => {
  const document = parse(value)
  const nodes = evaluateXPathToNodes(expression, document, null, null, namespacesOf(document)) as Node[]
  if (nodes.some((node) => node.nodeType === Node.DOCUMENT_NODE)) {
    // Setting its text does nothing, and the payload would be sent as it was.
    throw new Error(`The replacement ${expression} selects the whole document, which has no text to replace: name an element or attribute in it`)
  }
  for (const node of nodes) {
    if (node.nodeType === Node.ATTRIBUTE_NODE) {
      ;(node as Attr).value = text
    } else {
      node.textContent = text
    }
  }
  // Not every browser writes the declaration back.
  return nodes.length ? (DECLARATION.exec(value as string)?.[0] ?? '') + new XMLSerializer().serializeToString(document).replace(DECLARATION, '') : undefined
}
