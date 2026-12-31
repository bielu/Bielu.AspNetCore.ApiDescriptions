import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { parseJsonPointer, resolveStepTarget } from '../src/helpers/resolve-target'
import type { ArazzoDocument } from '../src/types'

const petsApi = {
  openapi: '3.1.0',
  info: { title: 'Pets' },
  'x-scalar-original-source-url': 'https://app.test/openapi/v1.json',
  paths: {
    '/pets/{id}': {
      get: { operationId: 'getPet', summary: 'Get a pet' },
      put: { $ref: '#/components/pathItems/updatePet' },
    },
  },
  components: { pathItems: { updatePet: { operationId: 'updatePet' } } },
}

const eventsApi = {
  asyncapi: '3.0.0',
  info: { title: 'Events' },
  // Configured relative, as Scalar.AspNetCore does.
  'x-scalar-original-source-url': '/asyncapi/v1.json',
  channels: { petAdopted: { address: 'pets.adopted' } },
  operations: {
    onPetAdopted: { action: 'receive', channel: { $ref: '#/channels/petAdopted' } },
  },
}

const documents = { pets: petsApi, events: eventsApi }

const arazzo: ArazzoDocument = {
  arazzo: '1.0.1',
  sourceDescriptions: [
    { name: 'petsApi', url: '/openapi/v1.json', type: 'openapi' },
    { name: 'eventsApi', url: '/asyncapi/v1.json', type: 'asyncapi' },
  ],
  workflows: [{ workflowId: 'adopt', summary: 'Adopt a pet' }],
}

beforeEach(() => {
  vi.stubGlobal('location', { href: 'https://app.test/scalar/' })
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('parseJsonPointer', () => {
  it('unescapes ~1/~0 and percent-encoding', () => {
    // Arrange / Act / Assert
    expect(parseJsonPointer('/paths/~1pets~1%7Bid%7D/get')).toEqual(['paths', '/pets/{id}', 'get'])
    expect(parseJsonPointer('/a~0b')).toEqual(['a~b'])
  })

  it('keeps a segment that is not valid percent-encoding', () => {
    // Arrange / Act / Assert
    expect(parseJsonPointer('/100%')).toEqual(['100%'])
  })
})

describe('resolveStepTarget', () => {
  it('resolves an OpenAPI operationId across source descriptions', () => {
    // Arrange / Act
    const target = resolveStepTarget(arazzo, { stepId: 's', operationId: 'getPet' }, documents)

    // Assert
    expect(target).toMatchObject({
      kind: 'operation',
      identifier: 'getPet',
      documentName: 'pets',
      method: 'get',
      path: '/pets/{id}',
      operation: { summary: 'Get a pet' },
    })
  })

  it('follows a $ref to find an operation', () => {
    // Arrange / Act
    const target = resolveStepTarget(arazzo, { stepId: 's', operationId: 'updatePet' }, documents)

    // Assert
    expect(target).toMatchObject({ kind: 'operation', method: 'put', path: '/pets/{id}' })
  })

  it('prefers the $ref-value Scalar resolved', () => {
    // Arrange
    const resolved = {
      pets: {
        ...petsApi,
        paths: { '/x': { get: { $ref: '#/nowhere', '$ref-value': { operationId: 'fromStore' } } } },
      },
    }

    // Act
    const target = resolveStepTarget(arazzo, { stepId: 's', operationId: 'fromStore' }, resolved)

    // Assert
    expect(target).toMatchObject({ kind: 'operation', path: '/x', method: 'get' })
  })

  it('does not take an inherited property for an AsyncAPI operation', () => {
    // Arrange
    const withConstructor = {
      ...documents,
      pets: { ...petsApi, paths: { '/build': { post: { operationId: 'constructor' } } } },
    }
    const eventsFirst: ArazzoDocument = { ...arazzo, sourceDescriptions: [...arazzo.sourceDescriptions!].reverse() }

    // Act
    const target = resolveStepTarget(eventsFirst, { stepId: 's', operationId: 'constructor' }, withConstructor)

    // Assert
    expect(target).toMatchObject({ kind: 'operation', documentName: 'pets', path: '/build', method: 'post' })
  })

  it('resolves an operationPath through a referenced Path Item', () => {
    // Arrange
    const referenced = {
      pets: {
        ...petsApi,
        paths: { '/pets': { $ref: '#/components/pathItems/pets' } },
        components: { pathItems: { pets: { get: { operationId: 'listPets' } } } },
      },
    }
    const operationPath = '{$sourceDescriptions.petsApi.url}#/paths/~1pets/get'

    // Act
    const target = resolveStepTarget(arazzo, { stepId: 's', operationPath }, referenced)

    // Assert
    expect(target).toMatchObject({ kind: 'operation', path: '/pets', method: 'get', operation: { operationId: 'listPets' } })
  })

  it('stops following a cyclic reference', () => {
    // Arrange
    const cyclic = {
      pets: { ...petsApi, paths: { '/a': { $ref: '#/paths/~1b' }, '/b': { $ref: '#/paths/~1a' } } },
    }
    const operationPath = '{$sourceDescriptions.petsApi.url}#/paths/~1a/get'

    // Act
    const target = resolveStepTarget(arazzo, { stepId: 's', operationPath }, cyclic)

    // Assert
    expect(target).toMatchObject({ kind: 'operation', identifier: operationPath, operation: undefined })
  })

  it('narrows a qualified operationId to its source', () => {
    // Arrange / Act
    const wrongSource = resolveStepTarget(arazzo, { stepId: 's', operationId: '$sourceDescriptions.eventsApi.getPet' }, documents)
    const rightSource = resolveStepTarget(arazzo, { stepId: 's', operationId: '$sourceDescriptions.petsApi.getPet' }, documents)

    // Assert
    expect(wrongSource).toMatchObject({ kind: 'operation', documentName: undefined })
    expect(rightSource).toMatchObject({ kind: 'operation', documentName: 'pets', path: '/pets/{id}' })
  })

  it('resolves an AsyncAPI operation id and its channel', () => {
    // Arrange / Act
    const target = resolveStepTarget(arazzo, { stepId: 's', operationId: 'onPetAdopted' }, documents)

    // Assert
    expect(target).toMatchObject({
      kind: 'channel',
      documentName: 'events',
      channelName: 'petAdopted',
      channel: { address: 'pets.adopted' },
      operation: { action: 'receive' },
    })
  })

  describe('a channel Scalar re-keyed when it upgraded an AsyncAPI 2.x document', () => {
    // AsyncAPI 2.x keys a channel by its address. Scalar's upgrade to 3.x keys it by a slug and keeps the address.
    const channelPath = '{$sourceDescriptions.eventsApi.url}#/channels/dev.pets.pet_adopted'
    const upgraded = {
      asyncapi: '3.1.0',
      'x-original-aas-version': '2.6.0',
      'x-scalar-original-source-url': '/asyncapi/v1.json',
      channels: {
        'dev-pets-pet-adopted': { address: 'dev.pets.pet_adopted' },
        'pets-slash-adopted': { address: 'pets/adopted' },
      },
    }

    it('resolves by the address the source document keys it by', () => {
      // Arrange / Act
      const target = resolveStepTarget(arazzo, { stepId: 's', channelPath }, { events: upgraded })

      // Assert: the loaded document's own key, which its page in Scalar is found by
      expect(target).toMatchObject({
        kind: 'channel',
        documentName: 'events',
        channelName: 'dev-pets-pet-adopted',
        channel: { address: 'dev.pets.pet_adopted' },
      })
    })

    it('resolves an address with an escaped slash', () => {
      // Arrange / Act
      const target = resolveStepTarget(
        arazzo,
        { stepId: 's', channelPath: '{$sourceDescriptions.eventsApi.url}#/channels/pets~1adopted' },
        { events: upgraded },
      )

      // Assert
      expect(target).toMatchObject({ documentName: 'events', channelName: 'pets-slash-adopted' })
    })

    it.each([
      ['orders~1created', 'orders-created', 'orders/created'],
      ['orders-created', 'orders-created-2', 'orders-created'],
      ['ref~1shared', 'ref-shared', 'ref/shared'],
    ])('resolves %s when keys and addresses overlap, or the channel is a reference', (pointer, channelName, address) => {
      // Arrange: what Scalar makes of the 2.x channels orders/created, orders-created, and ref/shared with a $ref
      const events = {
        ...upgraded,
        channels: {
          'orders-created': { address: 'orders/created' },
          'orders-created-2': { address: 'orders-created' },
          'ref-shared': { address: 'ref/shared', $ref: '#/components/channels/shared', messages: {} },
        },
        components: { channels: { shared: { description: 'Shared' } } },
      }

      // Act
      const target = resolveStepTarget(arazzo, { stepId: 's', channelPath: `{$sourceDescriptions.eventsApi.url}#/channels/${pointer}` }, { events })

      // Assert
      expect(target).toMatchObject({ documentName: 'events', channelName, channel: { address } })
    })

    it.each(['dev.pets.gone', 'dev-pets-pet-adopted'])('leaves an address the document does not have unresolved, also when it is the key of another (%s)', (address) => {
      // Arrange / Act
      const target = resolveStepTarget(
        arazzo,
        { stepId: 's', channelPath: `{$sourceDescriptions.eventsApi.url}#/channels/${address}` },
        { events: upgraded },
      )

      // Assert
      expect(target).toMatchObject({ kind: 'channel', documentName: undefined })
    })

    it('does not take an address for a key in a document written in AsyncAPI 3', () => {
      // Arrange / Act
      const target = resolveStepTarget(arazzo, { stepId: 's', channelPath }, { events: { ...upgraded, 'x-original-aas-version': '3.0.0' } })

      // Assert
      expect(target).toMatchObject({ kind: 'channel', documentName: undefined })
    })
  })

  it('resolves an operationPath', () => {
    // Arrange
    const operationPath = '{$sourceDescriptions.petsApi.url}#/paths/~1pets~1{id}/get'

    // Act
    const target = resolveStepTarget(arazzo, { stepId: 's', operationPath }, documents)

    // Assert
    expect(target).toMatchObject({ kind: 'operation', identifier: operationPath, method: 'get', path: '/pets/{id}' })
  })

  it('resolves a channelPath', () => {
    // Arrange
    const channelPath = '{$sourceDescriptions.eventsApi.url}#/channels/petAdopted'

    // Act
    const target = resolveStepTarget(arazzo, { stepId: 's', channelPath }, documents)

    // Assert
    expect(target).toMatchObject({ kind: 'channel', channelName: 'petAdopted', channel: { address: 'pets.adopted' } })
  })

  it('resolves an operationPath into AsyncAPI operations', () => {
    // Arrange / Act
    const target = resolveStepTarget(
      arazzo,
      { stepId: 's', operationPath: '{$sourceDescriptions.eventsApi.url}#/operations/onPetAdopted' },
      documents,
    )

    // Assert
    expect(target).toMatchObject({ kind: 'channel', channelName: 'petAdopted' })
  })

  it('resolves a workflowId in the same document', () => {
    // Arrange / Act
    const target = resolveStepTarget(arazzo, { stepId: 's', workflowId: 'adopt' }, documents)

    // Assert
    expect(target).toMatchObject({ kind: 'workflow', identifier: 'adopt', workflow: { summary: 'Adopt a pet' } })
  })

  it.each([
    [{ stepId: 's', operationId: 'unknown' }, 'operation'],
    [{ stepId: 's', operationPath: '{$sourceDescriptions.missing.url}#/paths/~1x/get' }, 'operation'],
    [{ stepId: 's', operationPath: 'not-an-expression' }, 'operation'],
    [{ stepId: 's', channelPath: '{$sourceDescriptions.eventsApi.url}#/channels/missing' }, 'channel'],
  ])('keeps the identifier of a target it cannot resolve: %j', (step, kind) => {
    // Arrange / Act
    const target = resolveStepTarget(arazzo, step, documents)

    // Assert
    expect(target).toMatchObject({ kind, documentName: undefined })
  })

  it('does not resolve when the source document is not loaded', () => {
    // Arrange / Act
    const target = resolveStepTarget(arazzo, { stepId: 's', operationId: 'getPet' }, {})

    // Assert
    expect(target).toMatchObject({ kind: 'operation', identifier: 'getPet', documentName: undefined })
  })

  it('resolves a source loaded from another URL by the document\'s $self', () => {
    // Arrange: Scalar loaded the document through service discovery, while the source names its public URL
    const authApi = {
      openapi: '3.2.0',
      $self: 'https://login.test/openapi/v1.json',
      'x-scalar-original-source-url': 'https://authservice/openapi/v1.json',
      paths: { '/connect/token': { post: { operationId: 'token' } } },
    }
    const withAuth: ArazzoDocument = {
      ...arazzo,
      sourceDescriptions: [{ name: 'auth', url: 'https://login.test/openapi/v1.json', type: 'openapi' }],
    }

    // Act
    const target = resolveStepTarget(withAuth, { stepId: 's', operationId: 'token' }, { auth: authApi })

    // Assert
    expect(target).toMatchObject({ kind: 'operation', identifier: 'token', documentName: 'auth', sourceName: 'auth' })
  })

  it('resolves a relative $self against where the document was loaded from', () => {
    // Arrange
    const authApi = {
      openapi: '3.2.0',
      $self: '/openapi/v1.json',
      'x-scalar-original-source-url': 'https://login.test/docs/openapi.json',
      paths: { '/connect/token': { post: { operationId: 'token' } } },
    }
    const withAuth: ArazzoDocument = {
      ...arazzo,
      sourceDescriptions: [{ name: 'auth', url: 'https://login.test/openapi/v1.json', type: 'openapi' }],
    }

    // Act
    const target = resolveStepTarget(withAuth, { stepId: 's', operationId: 'token' }, { auth: authApi })

    // Assert
    expect(target).toMatchObject({ documentName: 'auth' })
  })

  it('returns undefined for a step without a target', () => {
    // Arrange / Act / Assert
    expect(resolveStepTarget(arazzo, { stepId: 's' }, documents)).toBeUndefined()
  })
})

describe('resolveStepTarget with OpenAPI 3.2 operations', () => {
  const ordersApi = {
    openapi: '3.2.0',
    info: { title: 'Orders' },
    'x-scalar-original-source-url': 'https://app.test/openapi/orders.json',
    paths: {
      '/orders': {
        query: { operationId: 'searchOrders', summary: 'Search orders' },
        additionalOperations: { COPY: { operationId: 'copyOrder', summary: 'Copy an order' } },
        servers: [{ url: 'https://orders.test' }],
      },
    },
  }
  const ordersArazzo: ArazzoDocument = {
    arazzo: '1.0.1',
    sourceDescriptions: [{ name: 'ordersApi', url: '/openapi/orders.json', type: 'openapi' }],
    workflows: [{ workflowId: 'orders' }],
  }
  const ordersDocuments = { orders: ordersApi }

  it.each([
    ['searchOrders', 'query', 'Search orders'],
    ['copyOrder', 'COPY', 'Copy an order'],
  ])('resolves the operationId %s of a query or additionalOperations entry', (operationId, method, summary) => {
    // Arrange / Act
    const target = resolveStepTarget(ordersArazzo, { stepId: 's', operationId }, ordersDocuments)

    // Assert
    expect(target).toMatchObject({ kind: 'operation', method, path: '/orders', operation: { summary } })
  })

  it.each([
    ['/paths/~1orders/query', 'query', 'Search orders'],
    ['/paths/~1orders/additionalOperations/COPY', 'COPY', 'Copy an order'],
  ])('resolves the operationPath %s', (pointer, method, summary) => {
    // Arrange / Act
    const target = resolveStepTarget(
      ordersArazzo,
      { stepId: 's', operationPath: `{$sourceDescriptions.ordersApi.url}#${pointer}` },
      ordersDocuments,
    )

    // Assert
    expect(target).toMatchObject({ kind: 'operation', method, path: '/orders', operation: { summary } })
  })

  it.each(['/paths/~1orders/servers', '/paths/~1orders/additionalOperations'])(
    'does not take %s, which is no operation, for one',
    (pointer) => {
      // Arrange / Act
      const target = resolveStepTarget(
        ordersArazzo,
        { stepId: 's', operationPath: `{$sourceDescriptions.ordersApi.url}#${pointer}` },
        ordersDocuments,
      )

      // Assert
      expect(target?.kind === 'operation' && target.operation !== undefined && target.method !== undefined).toBe(false)
    },
  )
})

describe('resolveStepTarget with OpenAPI webhooks', () => {
  const shopApi = {
    openapi: '3.2.0',
    'x-scalar-original-source-url': 'https://app.test/openapi/shop.json',
    paths: { '/banks': { query: { operationId: 'GetAllBanks' } } },
    webhooks: { CreateBank: { post: { operationId: 'CreateBank', summary: 'A bank was created' } } },
  }
  const shopArazzo: ArazzoDocument = {
    arazzo: '1.0.1',
    sourceDescriptions: [{ name: 'shop', url: '/openapi/shop.json', type: 'openapi' }],
    workflows: [{ workflowId: 'banks' }],
  }
  const shopDocuments = { shop: shopApi }

  it.each([
    ['operationId', { operationId: 'CreateBank' }],
    ['operationPath', { operationPath: '{$sourceDescriptions.shop.url}#/webhooks/CreateBank/post' }],
  ])('resolves a webhook operation by %s, named rather than at a path', (_, step) => {
    // Arrange / Act
    const target = resolveStepTarget(shopArazzo, { stepId: 's', ...step }, shopDocuments)

    // Assert
    expect(target).toMatchObject({
      kind: 'operation',
      method: 'post',
      path: undefined,
      webhook: 'CreateBank',
      operation: { summary: 'A bank was created' },
    })
  })

  it('still resolves a path operation of a document that has webhooks', () => {
    // Arrange / Act
    const target = resolveStepTarget(shopArazzo, { stepId: 's', operationId: 'GetAllBanks' }, shopDocuments)

    // Assert
    expect(target).toMatchObject({ kind: 'operation', method: 'query', path: '/banks' })
    expect(target).not.toHaveProperty('webhook')
  })
})

describe('resolveStepTarget with operations beside a Path Item $ref', () => {
  const api = {
    openapi: '3.2.0',
    'x-scalar-original-source-url': 'https://app.test/openapi/refs.json',
    paths: { '/orders': { $ref: '#/components/pathItems/orders', post: { operationId: 'createOrder' } } },
    webhooks: { orderShipped: { $ref: '#/components/pathItems/shipped', post: { operationId: 'shippedPost' } } },
    components: {
      pathItems: {
        orders: { get: { operationId: 'listOrders' } },
        shipped: { put: { operationId: 'shippedPut' } },
      },
    },
  }
  const refsArazzo: ArazzoDocument = {
    arazzo: '1.0.1',
    sourceDescriptions: [{ name: 'refs', url: '/openapi/refs.json', type: 'openapi' }],
    workflows: [{ workflowId: 'refs' }],
  }
  const refsDocuments = { refs: api }

  it.each([
    ['createOrder', { path: '/orders', method: 'post' }],
    ['listOrders', { path: '/orders', method: 'get' }],
    ['shippedPost', { webhook: 'orderShipped', method: 'post' }],
    ['shippedPut', { webhook: 'orderShipped', method: 'put' }],
  ])('finds %s, declared beside the $ref or in its target', (operationId, expected) => {
    // Arrange / Act
    const target = resolveStepTarget(refsArazzo, { stepId: 's', operationId }, refsDocuments)

    // Assert
    expect(target).toMatchObject({ kind: 'operation', ...expected, operation: { operationId } })
  })

  it.each([
    ['/paths/~1orders/post', 'createOrder'],
    ['/paths/~1orders/get', 'listOrders'],
    ['/webhooks/orderShipped/post', 'shippedPost'],
    ['/webhooks/orderShipped/put', 'shippedPut'],
  ])('resolves the operationPath %s', (pointer, operationId) => {
    // Arrange / Act
    const target = resolveStepTarget(
      refsArazzo,
      { stepId: 's', operationPath: `{$sourceDescriptions.refs.url}#${pointer}` },
      refsDocuments,
    )

    // Assert
    expect(target).toMatchObject({ kind: 'operation', operation: { operationId } })
  })
})
