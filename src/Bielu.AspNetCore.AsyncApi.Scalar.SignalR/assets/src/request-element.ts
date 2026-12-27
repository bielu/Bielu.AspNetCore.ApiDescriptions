import { registerConsoleElement } from '@bielu/scalar-core'
import SignalRRequestButton from './components/SignalRRequestButton.vue'
import { SIGNALR_PLUGIN_SPEC } from './plugin'
import { SIGNALR_REQUEST_TAG } from './requests'

/** Registers the operations' **Test Request** button. Its styles are the console's. */
export const registerRequestElement = (): void =>
  registerConsoleElement({ ...SIGNALR_PLUGIN_SPEC, elementTag: SIGNALR_REQUEST_TAG, stylesId: 'bielu-signalr-styles' }, SignalRRequestButton)
