import { shallowRef } from 'vue'

/** The element of the **Test Request** button in an operation's header. */
export const SIGNALR_REQUEST_TAG = 'bielu-signalr-request'

/** The hub methods the console on the page can call, by operation key. */
export const callableOperations = shallowRef<ReadonlySet<string>>(new Set())

/** Opens the console's request dialog for an operation; the console on the page provides it. */
export const openRequest = shallowRef<((operationKey: string) => void) | null>(null)
