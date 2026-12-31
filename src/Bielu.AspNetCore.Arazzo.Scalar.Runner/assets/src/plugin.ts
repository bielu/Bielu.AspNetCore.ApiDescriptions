import { DOCUMENT_AUTHENTICATION_VIEW, WORKFLOW_ACTIONS_VIEW } from '@bielu/scalar-arazzo/helpers/plugin-actions'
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
  /** Calls the APIs from the page itself, also when Scalar has a proxy (`proxyUrl`) for its Test Request. */
  ignoreProxy?: boolean
}

/** The window global `WithArazzoRunnerOptions` of the .NET package writes the options to. */
export const RUNNER_OPTIONS_GLOBAL = '__BIELU_SCALAR_ARAZZO_RUNNER__'

/** The options the .NET package wrote to the page. */
export const optionsFromPage = (): ArazzoRunnerOptions => {
  const options = (globalThis as Record<string, unknown>)[RUNNER_OPTIONS_GLOBAL] as ArazzoRunnerOptions | undefined
  return options?.ignoreProxy === true ? { ignoreProxy: true } : {}
}

/** Reads the options from the plugin module's own URL (`scalar-plugin.mjs?brokerPath=…`), all that `pluginUrls` offers. */
export const optionsFromModuleUrl = (moduleUrl: string): ArazzoRunnerOptions => {
  const query = new URL(moduleUrl).searchParams
  const brokerPath = query.get('brokerPath')
  const askExtension = query.get('askExtension')
  return { ...(brokerPath ? { brokerPath } : {}), ...(askExtension && /^x-./.test(askExtension) ? { askExtension } : {}), ...(query.get('ignoreProxy') === 'true' ? { ignoreProxy: true } : {}) }
}

/** A view the plugin contributes, structurally matching `ActionViewComponent` of scalar/scalar#11558. */
export type ArazzoRunnerView = { component: unknown; renderer?: unknown; props?: Record<string, unknown> }

/**
 * The plugin, structurally matching Scalar's `ApiReferencePlugin` (checked by `test/scalar-contract.ts`). Declared
 * here in full, so the published declarations need neither `@bielu/scalar-arazzo` nor a version of `@scalar/types`.
 */
export type ArazzoRunnerPlugin = () => {
  name: string
  /** Always empty: the plugin contributes views, not OpenAPI extensions. */
  extensions: never[]
  hooks: {
    onInit: (context: { auth?: unknown }) => void
    onConfigChange: (context: { auth?: unknown }) => void
  }
  views: {
    'arazzo.workflow.actions': ArazzoRunnerView[]
    'arazzo.document.authentication': ArazzoRunnerView[]
    /** Never set. Scalar's type only knows its own views, and TypeScript refuses one that has none of them. */
    'content.end'?: never[]
  }
}

/**
 * Creates the plugin that adds **Run** to every Arazzo workflow, and Scalar's **Authentication** section to the document.
 *
 * It only contributes views: `arazzo.workflow.actions`, the way scalar/scalar#11558 lets plugins add buttons to
 * AsyncAPI operations and channels, and `arazzo.document.authentication`. Whoever renders the document renders them,
 * the first with `document`, `documents`, `entry`, `workflow`, `eventBus` and `options` as props. That is
 * `@bielu/scalar-arazzo`'s document view today, and Scalar itself once it supports Arazzo. A component is a custom element's tag, so it works whichever copy of Vue renders it.
 */
export const createArazzoRunnerPlugin = (options: ArazzoRunnerOptions = {}): ArazzoRunnerPlugin => {
  const plugin: ArazzoRunnerPlugin = () => ({
    name: RUNNER_PLUGIN_NAME,
    extensions: [],
    // The credentials of Scalar's Authentication section, for the calls a run makes.
    hooks: {
      onInit: ({ auth }) => setAuthState(auth),
      onConfigChange: ({ auth }) => setAuthState(auth),
    },
    views: {
      [WORKFLOW_ACTIONS_VIEW]: [{ component: RUNNER_ELEMENT_SPEC.elementTag, props: { ...options } }],
      [DOCUMENT_AUTHENTICATION_VIEW]: [{ component: AUTHENTICATION_ELEMENT_SPEC.elementTag }],
    },
  })
  // Lets a page-level hook see the plugin is already registered without invoking it.
  ;(plugin as { pluginName?: string }).pluginName = RUNNER_PLUGIN_NAME
  return plugin
}
