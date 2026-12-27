import { existsSync, readFileSync } from 'node:fs'
import { dirname, join, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { describe, expect, it } from 'vitest'

const root = join(dirname(fileURLToPath(import.meta.url)), '..')
const { exports } = JSON.parse(readFileSync(join(root, 'package.json'), 'utf8')) as { exports: Record<string, unknown> }
const sources = Object.entries(exports).filter((entry): entry is [string, string] => typeof entry[1] === 'string' && entry[1].startsWith('./src/'))

/** Every package a source file imports, itself or through the files it imports. */
const packagesOf = (file: string, seen = new Set<string>()): string[] => {
  if (seen.has(file)) return []
  seen.add(file)
  return [...readFileSync(file, 'utf8').matchAll(/(?:from|import)\s*\(?\s*['"]([^'"]+)['"]/g)].flatMap(([, target]) =>
    target!.startsWith('.') ? packagesOf(resolve(dirname(file), `${target}.ts`), seen) : [target!],
  )
}

describe('the source modules the package exports', () => {
  it('are listed one by one, and exist', () => {
    // Assert: a pattern would also offer the helpers that need this repository's unpublished packages.
    expect(sources.length).toBeGreaterThan(0)
    expect(sources.filter(([name, path]) => name.includes('*') || !existsSync(join(root, path)))).toEqual([])
  })

  it.each(sources)('%s needs nothing a consumer would not have', (_, path) => {
    // Assert
    expect(packagesOf(join(root, path))).toEqual([])
  })
})
