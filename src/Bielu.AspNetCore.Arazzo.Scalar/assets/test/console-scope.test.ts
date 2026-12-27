// @vitest-environment happy-dom
import { authDocumentName, consoleScope, documentsFromScalarConfig, loadAsyncApiDocuments, resolveSelectedSchemes, scopeConsole, type FailedDocument } from '@bielu/scalar-core'
import { afterEach, describe, expect, it, vi } from 'vitest'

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
      { visible: false, documentNames: [] },
      { visible: false, documentNames: [] },
      { visible: true, documentNames: ['events'] },
    ])
  })

  it('knows a document configured under another name by its URL', () => {
    // Arrange
    const configured = [{ name: 'v1', url: new URL('/asyncapi/v1.json', document.baseURI).href }]

    // Act + Assert
    expect(consoleScope('events', configured, page)).toEqual({ visible: true, documentNames: ['v1'] })
    expect(consoleScope('shop', configured, page).visible).toBe(false)
  })

  it('shows a console about a document that is not on the page everywhere', () => {
    // Act + Assert
    expect(consoleScope('shop', [{ name: 'elsewhere', url: 'https://other.test/asyncapi.json' }], page)).toEqual({ visible: true, documentNames: null })
  })

  it('shows a console whose page is unknown, unless it is in one of its documents', () => {
    // Arrange
    const configured = [{ name: 'grpc', url: 'https://api.example.com/asyncapi/grpc.json' }]

    // Act + Assert
    expect(consoleScope('greeter', configured)).toEqual({ visible: true, documentNames: null })
    expect(consoleScope('grpc', configured)).toEqual({ visible: true, documentNames: ['grpc'] })
  })

  it('resolves URLs as the loader does, so with and without a leading slash is one document', () => {
    // Act + Assert
    expect(consoleScope('events', [{ name: 'v1', url: 'asyncapi/v1.json' }], page)).toEqual({ visible: true, documentNames: ['v1'] })
  })

  it('does not take two documents for one because they share a name', () => {
    // Arrange
    const onPage = [{ name: 'v1', url: '/openapi/v1.json' }, { name: 'v2', url: '/openapi/v2.json' }]

    // Act
    const scopes = ['v1', 'v2'].map((slug) => consoleScope(slug, [{ name: 'v1', url: '/asyncapi/v1.json' }], onPage))

    // Assert
    expect(scopes).toEqual([{ visible: true, documentNames: null }, { visible: true, documentNames: null }])
  })

  it('offers a document that is not on the page along with the one that is, but not in the others', () => {
    // Arrange
    const elsewhere = { name: 'elsewhere', url: 'https://other.test/asyncapi.json' }

    // Act + Assert
    expect(consoleScope('events', [elsewhere, page[2]!], page)).toEqual({ visible: true, documentNames: ['events', 'elsewhere'] })
    expect(consoleScope('shop', [elsewhere, page[2]!], page).visible).toBe(false)
  })

  it('hides a console that has nothing to show, and never one that stands on its own', () => {
    // Act + Assert
    expect(consoleScope('events', [], page).visible).toBe(false)
    expect(consoleScope(null, [], page).visible).toBe(true)
  })
})

describe('documentsFromScalarConfig', () => {
  // The names are what normalizeConfigurations of @scalar/api-reference 1.80.0 answers for the same configuration.
  it.each([
    ['a URL only', { sources: [{ url: '/a.json' }, { url: '/b.json' }] }, ['api-1', 'api-2']],
    ['a title and a slug', { sources: [{ title: 'Order Events', slug: 'events', url: '/a.json' }] }, ['events']],
    ['a slug only', { sources: [{ slug: 'Order Events', url: '/a.json' }] }, ['order-events']],
    ['one title twice', { sources: [{ title: 'Events', url: '/a.json' }, { title: 'Events', url: '/a.json' }] }, ['events', 'events-1']],
    ['a source without a document', { sources: [{ title: 'None' }, { url: '/b.json' }] }, ['api-1']],
    ['content as text', { sources: [{ content: '{"openapi":"3.1.0"}' }, { url: '/b.json' }] }, ['api-1', 'api-2']],
    ['no sources', { url: '/a.json', title: 'Events' }, ['events']],
  ])('names documents by the slug Scalar gives them: %s', (_, config, expected) => {
    // Act + Assert
    expect(documentsFromScalarConfig(config).map(({ name }) => name)).toEqual(expected)
  })

  it('shows a console in a document Scalar named itself', () => {
    // Arrange
    const documents = documentsFromScalarConfig({ sources: [{ url: '/openapi/v1.json' }, { url: '/asyncapi/v1.json' }] })

    // Act + Assert
    expect(consoleScope('api-2', [documents[1]!], documents)).toEqual({ visible: true, documentNames: ['api-2'] })
    expect(consoleScope('api-1', [documents[1]!], documents).visible).toBe(false)
  })
})

describe('authDocumentName', () => {
  it('is the slug of the document on the page, whatever the console calls it', () => {
    // Act + Assert
    expect(authDocumentName('v1', [{ name: 'v1', url: '/asyncapi/v1.json' }], page)).toBe('events')
    expect(authDocumentName('elsewhere', [{ name: 'elsewhere', url: 'https://other.test/a.json' }], page)).toBe('elsewhere')
    expect(authDocumentName('grpc', [{ name: 'grpc', url: '/a.json' }])).toBe('grpc')
  })

  it('never is the slug of another document', () => {
    // Act + Assert: by its URL "shop" is the events document here, and a stranger to the page there.
    expect(authDocumentName('shop', [{ name: 'shop', url: '/asyncapi/v1.json' }], page)).toBe('events')
    expect(authDocumentName('Shop', [{ name: 'Shop', url: 'https://other.test/a.json' }], page)).toBeUndefined()
  })

  it('does not find credentials under another name when neither has letters to compare', () => {
    // Arrange
    const secrets = { type: 'http', 'x-scalar-secret-token': 'secret' }
    const auth = { export: () => ({ 事件: {} }), getAuthSecrets: (name: string) => (name === '事件' ? secrets : undefined), getAuthSelectedSchemas: () => undefined }

    // Act + Assert
    expect(resolveSelectedSchemes('订单', { bearer: { type: 'http', scheme: 'bearer' } }, auth)).toEqual([])
    expect(resolveSelectedSchemes('事件', { bearer: { type: 'http', scheme: 'bearer' } }, auth)).toHaveLength(1)
  })
})

describe('loadAsyncApiDocuments', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })
  const load = async (answer: () => Promise<Response>, url = '/a.json', discovered = true) => {
    vi.stubGlobal('fetch', answer)
    const failed: FailedDocument[] = []
    const loaded = await loadAsyncApiDocuments([{ name: 'a', url, discovered }], failed)
    return { loaded: loaded.length, failed }
  }

  it('reports a document that could not be loaded', async () => {
    // Act + Assert
    expect(await load(async () => new Response('', { status: 500 }))).toEqual({ loaded: 0, failed: [{ name: 'a', reason: 'HTTP 500' }] })
    expect((await load(async () => Promise.reject(new TypeError('Failed to fetch')))).failed).toHaveLength(1)
  })

  it('does not take another kind of document for a failed one', async () => {
    // Act + Assert
    expect(await load(async () => new Response('openapi: 3.1.0'))).toEqual({ loaded: 0, failed: [] })
    expect(await load(async () => Response.json({ openapi: '3.1.0' }))).toEqual({ loaded: 0, failed: [] })
    expect(await load(async () => Response.json({ asyncapi: '3.0.0' }))).toEqual({ loaded: 1, failed: [] })
  })

  it('reports an unreachable document of another origin only when it was named for the console', async () => {
    // Arrange: Scalar may have loaded it through its proxy, and nobody said it is an AsyncAPI one.
    const unreachable = async () => Promise.reject(new TypeError('Failed to fetch'))

    // Act + Assert
    expect((await load(unreachable, 'https://other.test/a.json')).failed).toEqual([])
    expect((await load(unreachable, 'https://other.test/a.json', false)).failed).toHaveLength(1)
  })
})

describe('scopeConsole', () => {
  const about = (found: string[], failed: FailedDocument[] = []) => ({ documents: page, found, failed, pageDocuments: page })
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
    scopeConsole('bielu-test', shop, about(['events']))
    scopeConsole('bielu-test', events, about(['events']))

    // Assert
    expect(displays('shop')).toEqual(['none', 'none'])
    expect(displays('events')).not.toContain('none')
  })

  it('shows a console whose documents failed to load, so it can say so', () => {
    // Arrange
    const [shop, events] = [add('shop'), add('events')]
    const failed = [{ name: 'events', reason: 'HTTP 500' }]

    // Act
    const scopes = [scopeConsole('bielu-test', shop, about([], failed)), scopeConsole('bielu-test', events, about([], failed))]

    // Assert
    expect(scopes.map(({ visible, failures }) => ({ visible, failures }))).toEqual([{ visible: false, failures: [] }, { visible: true, failures: failed }])
    expect(displays('events')).not.toContain('none')
  })

  it('shows a console that has no documents to look in, or went wrong', () => {
    // Act + Assert
    expect(scopeConsole('bielu-test', add('shop')).visible).toBe(true)
    expect(displays('shop')).not.toContain('none')
  })

  it('keeps two Scalar references on one page apart', () => {
    // Arrange
    const reference = () => {
      const element = document.body.appendChild(Object.assign(document.createElement('div'), { className: 'scalar-api-reference' }))
      element.innerHTML = `<div id="${idOf('api-1')}"><b></b></div>`
      return element.querySelector('b')!
    }
    const [first, second] = [reference(), reference()]

    // Act
    scopeConsole('bielu-two', first, { documents: [{ name: 'api-1' }], found: ['api-1'], failed: [], pageDocuments: [{ name: 'api-1' }] })
    scopeConsole('bielu-two', second, { documents: [{ name: 'api-1' }], found: [], failed: [], pageDocuments: [{ name: 'api-1' }] })
    const css = document.getElementById('bielu-two-visibility')!.textContent!
    const marks = [first, second].map((element) => element.closest('.scalar-api-reference')!.getAttribute('data-bielu-reference'))

    // Assert: the first is exempt from hiding, the second is not.
    expect(marks[0]).not.toBe(marks[1])
    expect(css).toContain(`:not([data-bielu-reference="${marks[0]}"] [id^="api-1/plugin-view/"])`)
    expect(css).not.toContain(`data-bielu-reference="${marks[1]}"`)

    // Act: once the first is gone, nothing is left of it.
    first.closest('.scalar-api-reference')!.remove()
    scopeConsole('bielu-two', second, { documents: [{ name: 'api-1' }], found: [], failed: [], pageDocuments: [{ name: 'api-1' }] })

    // Assert
    expect(document.getElementById('bielu-two-visibility')!.textContent).not.toContain(':not(')
  })
})
