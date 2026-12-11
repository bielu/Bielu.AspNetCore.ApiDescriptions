import { describe, expect, it } from 'vitest'
import {
  canToggleParamShape,
  defaultParamShape,
  defaultVariables,
  initialParams,
  paramNames,
  parseParams,
  reshapeParams,
  serverVariables,
  shapeParams,
  skeletonRequestParams,
  structureOf,
  substituteVariables,
  toRequestParams,
  transportOf,
  unresolvedParams,
} from '../src/helpers/jsonrpc-request'
import { methodEntries, resolveMethod, type OpenRpcContentDescriptor, type Resolution, type ResolvedMethod } from '../src/helpers/resolve'
import calculator from './fixtures/calculator.openrpc.json'
import refs from './fixtures/refs.openrpc.json'

const resolved = (document: unknown, name: string): ResolvedMethod => {
  for (const entry of methodEntries(document)) {
    const method = resolveMethod(document, entry)
    if (method.ok && method.value.name === name) {
      return method.value
    }
  }
  throw new Error(`no method ${name}`)
}

const inline = (value: OpenRpcContentDescriptor): Resolution<OpenRpcContentDescriptor> => ({ ok: true, value })

describe('param shape', () => {
  it('defaultParamShape_ByPosition_IsArrayElseObject', () => {
    // Act / Assert
    expect(defaultParamShape('by-position')).toBe('array')
    expect(defaultParamShape('by-name')).toBe('object')
    expect(defaultParamShape('either')).toBe('object')
    expect(defaultParamShape(undefined)).toBe('object')
  })

  it('canToggleParamShape_OnlyForEither', () => {
    // Act / Assert
    expect(canToggleParamShape(undefined)).toBe(true)
    expect(canToggleParamShape('either')).toBe(true)
    expect(canToggleParamShape('by-name')).toBe(false)
    expect(canToggleParamShape('by-position')).toBe(false)
  })

  it('structureOf_FollowsTheEditorsShape', () => {
    // Act / Assert
    expect(structureOf([1])).toBe('by-position')
    expect(structureOf({ a: 1 })).toBe('by-name')
  })
})

describe('skeletonRequestParams', () => {
  it('skeletonRequestParams_Summarize_LeavesOutOptionalParamsWithoutAValueOfTheirOwn', () => {
    // Arrange
    const method = resolved(calculator, 'summarize')

    // Act
    const params = skeletonRequestParams(calculator, method.params)

    // Assert: `decimals: 0` would override the server's default precision, so it is not given.
    expect(params).toEqual([{ name: 'values', value: [0] }, { name: 'decimals' }])
    expect(shapeParams('summarize', params, 'object')).toEqual({ values: [0] })
  })

  it('skeletonRequestParams_OptionalWithOwnValuesAndUnresolved_AreHandled', () => {
    // Arrange
    const params: Resolution<OpenRpcContentDescriptor>[] = [
      inline({ name: 'a', required: true, schema: { type: 'number' } }),
      inline({ name: 'b', schema: { type: 'string' } }),
      inline({ name: 'c', schema: { enum: ['x', 'y'] } }),
      inline({ name: 'd', schema: { default: 2 } }),
      inline({ name: 'e', schema: { example: 'ex' } }),
      inline({ name: 'f', schema: { examples: [true] } }),
      inline({ name: 'g', schema: { const: 1 } }),
      inline({ name: 'h' }),
      { ok: false, ref: '#/x', reason: 'missing' },
      inline({ name: 'i', schema: 'not a schema' }),
    ]

    // Act
    const values = skeletonRequestParams(undefined, params)

    // Assert
    expect(values).toEqual([
      { name: 'a', value: 0 },
      { name: 'b' },
      { name: 'c', value: 'x' },
      { name: 'd', value: 2 },
      { name: 'e', value: 'ex' },
      { name: 'f', value: true },
      { name: 'g', value: 1 },
      { name: 'h' },
      {},
      { name: 'i' },
    ])
    expect(shapeParams('m', values, 'array')).toEqual([0, null, 'x', 2, 'ex', true, 1])
  })

  it('skeletonRequestParams_SchemaRef_IsFollowedThroughTheDocument', () => {
    // Arrange
    const document = { components: { schemas: { Item: { type: 'object', properties: { id: { type: 'integer' } } } } } }
    const params = [inline({ name: 'item', required: true, schema: { $ref: '#/components/schemas/Item' } })]

    // Act / Assert
    expect(skeletonRequestParams(document, params)).toEqual([{ name: 'item', value: { id: 0 } }])
  })
})

describe('initialParams', () => {
  it('initialParams_MethodByRefWithExample_UsesThePairing', () => {
    // Arrange
    const method = resolved(refs, 'getUser')

    // Act / Assert
    expect(initialParams(refs, method, 'object')).toEqual({ value: { id: 42 }, unresolved: [], external: [] })
    expect(initialParams(refs, method, 'array').value).toEqual([42])
  })

  it('initialParams_PairingAndExamplesByRef_AreFollowed', () => {
    // Arrange
    const method = resolved(refs, 'createUser')

    // Act / Assert
    expect(initialParams(refs, method, 'object').value).toEqual({ name: 'Ada', age: 36 })
  })

  it('initialParams_NoExample_BuildsASkeleton', () => {
    // Arrange
    const method = resolved(calculator, 'add')

    // Act / Assert
    expect(initialParams(calculator, method, 'array').value).toEqual([0, 0])
  })

  it('initialParams_UnresolvedPairing_FallsBackToASkeletonAndSaysSo', () => {
    // Arrange
    const document = {
      openrpc: '1.3.2',
      methods: [{ name: 'm', params: [{ name: 'a', required: true, schema: { type: 'string' } }], examples: [{ $ref: '#/nope' }] }],
    }
    const method = resolved(document, 'm')

    // Act / Assert
    expect(initialParams(document, method, 'object')).toEqual({ value: { a: 'string' }, unresolved: ['#/nope'], external: [] })
  })
})

describe('unresolvedParams', () => {
  it('unresolvedParams_CyclicParam_IsListedWithItsPosition', () => {
    // Arrange
    const method = resolved(refs, 'listUsers')

    // Act / Assert
    expect(unresolvedParams(method)).toEqual([{ position: 1, ref: '#/components/contentDescriptors/Loop', reason: 'cycle' }])
    expect(paramNames(method.params)).toEqual([undefined, 'limit'])
  })
})

describe('editor params', () => {
  const names = ['a', 'b']

  it('toRequestParams_ArrayAndObject_NameTheValues', () => {
    // Act / Assert
    expect(toRequestParams([1, 2, 3], names)).toEqual([
      { name: 'a', value: 1 },
      { name: 'b', value: 2 },
      { name: undefined, value: 3 },
    ])
    expect(toRequestParams({ b: 2 }, names)).toEqual([{ name: 'b', value: 2 }])
  })

  it('reshapeParams_ArrayToObject_NamesByPositionAndKeepsExtras', () => {
    // Act / Assert
    expect(reshapeParams('m', [1, 2, 3], names, 'object')).toEqual({ a: 1, b: 2, arg2: 3 })
  })

  it('reshapeParams_ArrayToObjectWithTakenFallbackNames_KeepsEveryValue', () => {
    // Act / Assert
    expect(reshapeParams('m', [10, 20], ['arg1'], 'object')).toEqual({ arg1: 10, arg2: 20 })
    expect(reshapeParams('m', [1, 2, 3], ['a', 'a'], 'object')).toEqual({ a: 1, arg1: 2, arg2: 3 })
    expect(reshapeParams('m', [1, 2], [undefined, 'arg0'], 'object')).toEqual({ arg1: 1, arg0: 2 })
  })

  it('reshapeParams_ObjectToArray_OrdersByParamsAndKeepsExtras', () => {
    // Act / Assert
    expect(reshapeParams('m', { b: 2, x: 9 }, names, 'array')).toEqual([null, 2, 9])
  })

  it('reshapeParams_SameShape_ReturnsTheValue', () => {
    // Arrange
    const object = { a: 1 }
    const array = [1]

    // Act / Assert
    expect(reshapeParams('m', object, names, 'object')).toBe(object)
    expect(reshapeParams('m', array, names, 'array')).toBe(array)
  })
})

describe('parseParams', () => {
  it('parseParams_Empty_MeansNoParams', () => {
    // Act / Assert
    expect(parseParams('  ', undefined)).toEqual({ ok: true, value: undefined })
  })

  it('parseParams_InvalidJson_SaysSo', () => {
    // Act
    const parsed = parseParams('{ "a": ', undefined)

    // Assert
    expect(parsed.ok).toBe(false)
    expect(!parsed.ok && parsed.error).toMatch(/not valid JSON/)
  })

  it('parseParams_Scalar_IsRejected', () => {
    // Act / Assert
    expect(parseParams('42', undefined)).toMatchObject({ ok: false, error: expect.stringMatching(/JSON object/) })
    expect(parseParams('null', undefined).ok).toBe(false)
  })

  it('parseParams_ShapeAgainstParamStructure_IsRejected', () => {
    // Act / Assert
    expect(parseParams('[1]', 'by-name')).toMatchObject({ ok: false, error: expect.stringMatching(/by name/) })
    expect(parseParams('{"a":1}', 'by-position')).toMatchObject({ ok: false, error: expect.stringMatching(/by position/) })
  })

  it('parseParams_Valid_ReturnsTheValue', () => {
    // Act / Assert
    expect(parseParams('{"a":1}', 'by-name')).toEqual({ ok: true, value: { a: 1 } })
    expect(parseParams('[1,2]', 'either')).toEqual({ ok: true, value: [1, 2] })
  })
})

describe('servers', () => {
  it('transportOf_PicksByScheme', () => {
    // Act / Assert
    expect(transportOf('ws://localhost:5280/rpc')).toBe('websocket')
    expect(transportOf(' WSS://example.com')).toBe('websocket')
    expect(transportOf('http://localhost')).toBe('http')
    expect(transportOf('https://example.com/rpc')).toBe('http')
    expect(transportOf('tcp://localhost:9000')).toBeUndefined()
    expect(transportOf('localhost/rpc')).toBeUndefined()
  })

  it('serverVariables_ReadsDefensively', () => {
    // Arrange
    const server = {
      url: 'x',
      variables: { host: { default: 'example.com', enum: ['example.com', 1], description: 'Host' }, port: {}, junk: 1 },
    }

    // Act / Assert
    expect(serverVariables(server)).toEqual({
      host: { default: 'example.com', enum: ['example.com', '1'], description: 'Host' },
      port: { default: '', enum: undefined, description: undefined },
    })
    expect(serverVariables({ url: 'x', variables: [] } as never)).toEqual({})
    expect(serverVariables(undefined)).toEqual({})
  })

  it('defaultVariables_TakesEachDefault', () => {
    // Act / Assert
    expect(defaultVariables({ url: 'x', variables: { host: { default: 'localhost' }, port: { default: 80 } } } as never)).toEqual({
      host: 'localhost',
      port: '80',
    })
  })

  it('substituteVariables_ReplacesKnownAndKeepsUnknown', () => {
    // Act / Assert
    expect(substituteVariables('ws://{host}:{port}/{path}', { host: 'example.com', port: '' })).toBe('ws://example.com:/{path}')
  })
})
