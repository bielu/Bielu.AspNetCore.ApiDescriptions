/**
 * The parts of an OpenRPC document (https://spec.open-rpc.org) the view reads. Only the fields read here are
 * declared, all optional where the specification allows it: the document is untrusted input from whichever
 * server wrote it, so everything is checked before it is used.
 */

/** A Reference Object: `{ "$ref": "#/components/..." }`. */
export type OpenRpcReference = { $ref: string }

/** The Info Object. */
export type OpenRpcInfo = {
  title?: string
  version?: string
  description?: string
}

/** A Server Object. */
export type OpenRpcServer = {
  name?: string
  url?: string
  summary?: string
  description?: string
}

/** A Method Object. */
export type OpenRpcMethod = {
  name: string
  summary?: string
  description?: string
  deprecated?: boolean
}

/** The Components Object: each member is a map of reusable objects by name. */
export type OpenRpcComponents = Record<string, Record<string, unknown> | undefined>

/** An OpenRPC document. */
export type OpenRpcDocument = {
  openrpc: string
  info?: OpenRpcInfo
  servers?: OpenRpcServer[]
  methods: (OpenRpcMethod | OpenRpcReference)[]
  components?: OpenRpcComponents
}

/** A sidebar entry contributed by a plugin document type (`PluginNavigationEntry` in `@scalar/types`). */
export type PluginNavigationEntry = {
  id: string
  title: string
  kind?: string
  children?: PluginNavigationEntry[]
}

/** The workspace event bus subset the plugin emits on. */
export type PluginEventBus = {
  emit: (event: string, payload: { id: string; open?: boolean }) => void
}
