import type { InjectionKey } from 'vue'

/**
 * Opens a section of the page by its id: a method's, the components page's, or a component group's or
 * component's (all of them sidebar entries). The document view provides it, so a link deep inside a method or a
 * schema goes through Scalar's own navigation (`scroll-to:nav-item`): Scalar scrolls, and updates the URL and the
 * sidebar, as for a sidebar click.
 */
export type NavigateTo = (id: string) => void

/** The key the document view provides {@link NavigateTo} under. */
export const NAVIGATE_KEY: InjectionKey<NavigateTo> = Symbol('bielu-openrpc-navigate')

/** Scrolls to an element of the page directly, for when there is no Scalar to navigate through. */
export const scrollToId = (id: string): void =>
  globalThis.document?.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: 'start' })
