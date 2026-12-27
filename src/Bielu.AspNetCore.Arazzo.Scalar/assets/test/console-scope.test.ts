// @vitest-environment happy-dom
import { consoleScope, scopeConsole } from '@bielu/scalar-core'
import { afterEach, describe, expect, it } from 'vitest'

// The console plugins share this through @bielu/scalar-core, which has no test setup of its own.
const page = [
  { name: 'workflows', url: '/arazzo/v1.json' },
  { name: 'shop', url: '/openapi/v1.json' },
  { name: 'events', url: '/asyncapi/v1.json' },
]

describe('consoleScope', () => {
  it('shows a console in the document it is about, and in no other', () => {
    // Act
    const scopes = ['workflows', 'shop', 'events'].map((slug) => consoleScope(slug, [page[2]!], page))

    // Assert
    expect(scopes).toEqual([
      { visible: false, documentName: null },
      { visible: false, documentName: null },
      { visible: true, documentName: 'events' },
    ])
  })

  it('knows a document configured under another name by its URL', () => {
    // Arrange
    const configured = [{ name: 'v1', url: new URL('/asyncapi/v1.json', document.baseURI).href }]

    // Act + Assert
    expect(consoleScope('events', configured, page)).toEqual({ visible: true, documentName: 'v1' })
    expect(consoleScope('shop', configured, page).visible).toBe(false)
  })

  it('shows a console about a document that is not on the page everywhere', () => {
    // Act + Assert
    expect(consoleScope('shop', [{ name: 'elsewhere', url: 'https://other.test/asyncapi.json' }], page)).toEqual({ visible: true, documentName: null })
  })

  it('shows a console whose page is unknown, unless it is in one of its documents', () => {
    // Arrange
    const configured = [{ name: 'grpc', url: 'https://api.example.com/asyncapi/grpc.json' }]

    // Act + Assert
    expect(consoleScope('greeter', configured)).toEqual({ visible: true, documentName: null })
    expect(consoleScope('grpc', configured)).toEqual({ visible: true, documentName: 'grpc' })
  })

  it('hides a console that has nothing to show, and never one that stands on its own', () => {
    // Act + Assert
    expect(consoleScope('events', [], page).visible).toBe(false)
    expect(consoleScope(null, [], page).visible).toBe(true)
  })
})

describe('scopeConsole', () => {
  afterEach(() => {
    document.body.innerHTML = ''
  })
  const idOf = (slug: string) => `${slug}/plugin-view/bielu-test/content.end/0`
  const add = (slug: string) => {
    document.body.insertAdjacentHTML('beforeend', `<li data-sidebar-id="${idOf(slug)}"></li><div id="${idOf(slug)}"><b></b></div>`)
    return document.getElementById(idOf(slug))!.firstElementChild!
  }
  const displays = (slug: string) => [document.querySelector(`[data-sidebar-id="${idOf(slug)}"]`)!, document.getElementById(idOf(slug))!].map((element) => getComputedStyle(element).display)

  it('hides the section and the sidebar entry together, one document at a time', () => {
    // Arrange
    const [shop, events] = [add('shop'), add('events')]

    // Act
    scopeConsole('bielu-test', shop, [page[2]!], page)
    scopeConsole('bielu-test', events, [page[2]!], page)

    // Assert
    expect(displays('shop')).toEqual(['none', 'none'])
    expect(displays('events')).not.toContain('none')
  })

  it('shows a console whose documents failed to load, so it can say so', () => {
    // Arrange
    const shop = add('shop')

    // Act
    const scope = scopeConsole('bielu-test', shop, undefined, page)

    // Assert
    expect(scope.visible).toBe(true)
    expect(displays('shop')).not.toContain('none')
  })
})
