import { readFileSync } from 'node:fs'
import { createRequire } from 'node:module'
import { describe, expect, it } from 'vitest'

const read = (path: string | URL) => readFileSync(path, 'utf8')
const scalar = read(createRequire(import.meta.url).resolve('@scalar/components/vue-styles.css'))
const runner = read(new URL('../src/runner.css', import.meta.url))

/** What `css` declares for exactly `selector`. */
const declarations = (css: string, selector: string) => {
  const rule = css.split(/(?<=[{}])/).findIndex((part) => part.trim().replace(/^\/\*[\s\S]*\*\/\s*/, '') === `${selector} {`)
  return rule < 0 ? '' : css.split(/(?<=[{}])/)[rule + 1]!
}
const animationOf = (css: string, selector: string) => /animation:[^;]*?(fadein-[\w-]+)/.exec(declarations(css, selector))?.[1]

describe('the run dialog', () => {
  // ScalarModal is transparent until its scoped animation has run. The page has that only if its Scalar has the same
  // version of the component as the one bundled here, so the runner brings it along.
  it.each(['.scalar-modal-layout', '.scalar-modal'])('fades in with the bundled %s, whatever Scalar version the page has', (part) => {
    // Arrange
    const scope = /\.scalar-modal-layout(\[data-v-\w+\])/.exec(scalar)?.[1]
    const expected = animationOf(scalar, `${part}${scope}`)

    // Act
    const animation = animationOf(runner, `.bielu-arazzo-runner-modal ${part}${scope}`)

    // Assert
    expect(expected).toBeDefined()
    expect(animation).toBe(expected)
    expect(runner).toContain(`@keyframes ${expected} {`)
  })
})
