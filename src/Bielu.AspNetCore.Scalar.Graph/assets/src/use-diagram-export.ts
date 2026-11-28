import { getCurrentInstance, onBeforeUnmount, ref } from 'vue'

import { downloadBlob, standaloneSvg, svgToPng } from './export'

/** What `useDiagramExport` exports, and under what name. */
export type DiagramExportSource = {
  /** The rendered diagram's `<svg>`, or nothing before it is drawn. */
  svg: () => SVGSVGElement | undefined
  /** The diagram's natural size: the exported file's size. */
  size: () => { width: number; height: number }
  /** The file name for an extension (`svg`, `png`, ...). */
  fileName: (extension: string) => string
}

/**
 * The actions of a diagram's export menu, for the plugin's own menu to call: download the diagram as SVG or PNG,
 * taken from the rendered diagram so they show what is on screen. `status` says what the last action did, for an
 * `aria-live` element, and clears after a moment; `say` sets it, for the menu's own extra items.
 */
export const useDiagramExport = (source: DiagramExportSource) => {
  const status = ref('')
  let clear: ReturnType<typeof setTimeout> | undefined
  const say = (message: string) => {
    status.value = message
    clearTimeout(clear)
    clear = setTimeout(() => (status.value = ''), 2500)
  }
  if (getCurrentInstance()) {
    onBeforeUnmount(() => clearTimeout(clear))
  }

  const downloadSvg = () => {
    const svg = source.svg()
    if (svg) {
      downloadBlob(
        new Blob([standaloneSvg(svg, source.size())], { type: 'image/svg+xml' }),
        source.fileName('svg'),
      )
      say('SVG downloaded')
    }
  }

  const downloadPng = async () => {
    const svg = source.svg()
    if (!svg) {
      return
    }
    const size = source.size()
    try {
      downloadBlob(await svgToPng(standaloneSvg(svg, size), size.width, size.height), source.fileName('png'))
      say('PNG downloaded')
    } catch {
      say('The PNG could not be made; try SVG')
    }
  }

  return { status, say, downloadSvg, downloadPng }
}
