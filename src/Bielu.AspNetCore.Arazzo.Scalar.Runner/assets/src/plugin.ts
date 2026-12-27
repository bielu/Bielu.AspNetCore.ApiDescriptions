import { type ActionViewComponent, DOCUMENT_AUTHENTICATION_VIEW, WORKFLOW_ACTIONS_VIEW } from '@bielu/scalar-arazzo/helpers/plugin-actions'
import { setAuthState } from '@bielu/scalar-core'

export const RUNNER_PLUGIN_NAME = 'bielu-arazzo-runner'

/** How the runner's element registers on the page (shared with `@bielu/scalar-core`'s element registration). */
export const RUNNER_ELEMENT_SPEC = {
  pluginName: RUNNER_PLUGIN_NAME,
  elementTag: 'bielu-arazzo-runner',
  sidebarLabel: 'Arazzo runner',
  stylesId: 'bielu-arazzo-runner-styles',
} as const

/** The element of the **Authentication** section, a second view of the same plugin. */
export const AUTHENTICATION_ELEMENT_SPEC = {
  pluginName: RUNNER_PLUGIN_NAME,
  elementTag: 'bielu-arazzo-authentication',
  sidebarLabel: 'Arazzo authentication',
  stylesId: 'bielu-arazzo-authentication-styles',
} as const

export type ArazzoRunnerOptions = {
  /** Where `MapScalarBrokerAssets()` serves the broker bridge. */
  brokerPath?: string
  /** The extension a step asks the reader for inputs with, during the run. Defaults to `x-ask`. */
  askExtension?: string
}

/**
 * Creates the plugin that adds **Run** to every Arazzo workflow, and Scalar's **Authentication** section to the document.
 *
 * It only contributes views: `arazzo.workflow.actions`, the way scalar/scalar#11558 lets plugins add buttons to
 * AsyncAPI operations and channels, and `arazzo.document.authentication`. Whoever renders the document renders them,
 * the first with `document`, `documents`, `entry`, `workflow`, `eventBus` and `options` as props. That is
 * `@bielu/scalar-arazzo`'s document view today, and Scalar itself once it supports Arazzo. A component is a custom element's tag, so it works whichever copy of Vue renders it.
 */
export const createArazzoRunnerPlugin = (options: ArazzoRunnerOptions = {}) => {
  const plugin = () => ({
    name: RUNNER_PLUGIN_NAME,
    extensions: [] as never[],
    // The credentials of Scalar's Authentication section, for the calls a run makes.
    hooks: {
      onInit: ({ auth }: { auth?: unknown }) => setAuthState(auth),
      onConfigChange: ({ auth }: { auth?: unknown }) => setAuthState(auth),
    },
    views: {
      [WORKFLOW_ACTIONS_VIEW]: [{ component: RUNNER_ELEMENT_SPEC.elementTag, props: { ...options } }] as ActionViewComponent[],
      [DOCUMENT_AUTHENTICATION_VIEW]: [{ component: AUTHENTICATION_ELEMENT_SPEC.elementTag }] as ActionViewComponent[],
    },
  })
  // Lets a page-level hook see the plugin is already registered without invoking it.
  ;(plugin as { pluginName?: string }).pluginName = RUNNER_PLUGIN_NAME
  return plugin
}

export type ArazzoRunnerPlugin = ReturnType<typeof createArazzoRunnerPlugin>
