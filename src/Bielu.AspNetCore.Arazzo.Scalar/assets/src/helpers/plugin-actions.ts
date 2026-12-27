/** The view slot for buttons in a workflow's header, named and shaped as Scalar's `asyncapi.operation.actions`. */
export const WORKFLOW_ACTIONS_VIEW = 'arazzo.workflow.actions'

/** The view slot after a document's sources, for what goes for all its workflows: the credentials to run them with. */
export const DOCUMENT_AUTHENTICATION_VIEW = 'arazzo.document.authentication'

/** A view a plugin contributes, structurally matching `ActionViewComponent` of scalar/scalar#11558. */
export type ActionViewComponent = { component: unknown; renderer?: unknown; props?: Record<string, unknown> }

/**
 * What the page's plugins contribute for a view, in registration order: what Scalar's plugin manager
 * does in `getActionComponents` (scalar/scalar#11558). Scalar hands this view its configuration but not its plugin
 * manager, so the plugins are read from there. Goes away when Scalar renders Arazzo itself.
 *
 * Asking a plugin's factory again gives the instance Scalar initialised where the page-level hook installed the plugins
 * (`installScalarPluginHook`). A page that passes `plugins` to Scalar itself needs a factory that returns one instance.
 */
export const pluginActions = (options: Record<string, unknown> | undefined, viewName: string): ActionViewComponent[] => {
  const plugins = Array.isArray(options?.plugins) ? (options.plugins as unknown[]) : []
  return plugins.flatMap((plugin) => {
    try {
      const views = typeof plugin === 'function' ? (plugin() as { views?: Record<string, unknown> } | undefined)?.views : undefined
      const components = views?.[viewName]
      return Array.isArray(components) ? (components as ActionViewComponent[]) : []
    } catch (error) {
      console.error('[bielu-arazzo] A plugin could not be read for its views.', error)
      return []
    }
  })
}
