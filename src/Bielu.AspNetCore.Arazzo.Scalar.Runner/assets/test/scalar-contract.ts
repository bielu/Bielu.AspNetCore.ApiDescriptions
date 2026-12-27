/**
 * Compile-time check that Scalar's plugin type accepts the runner next to the Arazzo view. Nothing here runs:
 * `npm run build` fails if either no longer fits.
 */
import type { ApiReferencePlugin } from '@scalar/types/api-reference'

import { createArazzoPlugin } from '../../../Bielu.AspNetCore.Arazzo.Scalar/assets/src/plugin'
import { createArazzoRunnerPlugin } from '../src/plugin'

export const plugins: ApiReferencePlugin[] = [createArazzoPlugin(), createArazzoRunnerPlugin()]
