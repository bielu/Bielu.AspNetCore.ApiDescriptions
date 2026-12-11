import { describe, expect, it } from 'vitest'
import { buildJsonRpcRequest, exampleRequestParams } from '../src/helpers/request'
import type { OpenRpcContentDescriptor, OpenRpcExample, Resolution } from '../src/helpers/resolve'

const params = [
  { name: 'a', value: 1 },
  { name: 'b', value: 2 },
]

describe('buildJsonRpcRequest', () => {
  it('buildJsonRpcRequest_ByName_ParamsAreAnObject', () => {
    // Act / Assert
    expect(buildJsonRpcRequest('add', params, 'by-name')).toEqual({ jsonrpc: '2.0', method: 'add', params: { a: 1, b: 2 }, id: 1 })
  })

  it('buildJsonRpcRequest_ByPosition_ParamsAreAnArrayInOrder', () => {
    // Act / Assert
    expect(buildJsonRpcRequest('add', params, 'by-position')).toEqual({ jsonrpc: '2.0', method: 'add', params: [1, 2], id: 1 })
  })

  it('buildJsonRpcRequest_EitherOrDefault_ParamsAreByName', () => {
    // Act / Assert
    expect(buildJsonRpcRequest('add', params, 'either').params).toEqual({ a: 1, b: 2 })
    expect(buildJsonRpcRequest('add', params).params).toEqual({ a: 1, b: 2 })
  })

  it('buildJsonRpcRequest_EitherWithUnnamedParam_FallsBackToPosition', () => {
    // Act / Assert
    expect(buildJsonRpcRequest('add', [{ value: 1 }, { name: 'b', value: 2 }], 'either').params).toEqual([1, 2])
    expect(buildJsonRpcRequest('add', [{ name: '', value: 1 }], 'by-name').params).toEqual([1])
  })

  it('buildJsonRpcRequest_ByPositionWithGap_KeepsLaterPositionsAndTrimsTheEnd', () => {
    // Act
    const request = buildJsonRpcRequest('f', [{ name: 'a' }, { name: 'b', value: 2 }, { name: 'c' }], 'by-position')

    // Assert
    expect(request.params).toEqual([null, 2])
  })

  it('buildJsonRpcRequest_ByNameWithMissingParam_LeavesItOut', () => {
    // Act / Assert
    expect(buildJsonRpcRequest('f', [{ name: 'a' }, { name: 'b', value: null }], 'by-name').params).toEqual({ b: null })
    expect(buildJsonRpcRequest('f', [{ value: undefined }, { name: 'b', value: 2 }], 'either').params).toEqual({ b: 2 })
  })

  it('buildJsonRpcRequest_NoParams_KeepsAnEmptyShape', () => {
    // Act / Assert
    expect(buildJsonRpcRequest('calc.version', [], 'by-position').params).toEqual([])
    expect(buildJsonRpcRequest('calc.version', [], 'by-name').params).toEqual({})
    expect(buildJsonRpcRequest('calc.version', []).params).toEqual({})
  })

  it('buildJsonRpcRequest_Id_DefaultsToOneAndNullMakesANotification', () => {
    // Act / Assert
    expect(buildJsonRpcRequest('f', [], 'either', 'abc').id).toBe('abc')
    expect(buildJsonRpcRequest('f', [], 'either', 7).id).toBe(7)
    const notification = buildJsonRpcRequest('f', [], 'either', null)
    expect('id' in notification).toBe(false)
    expect(JSON.stringify(buildJsonRpcRequest('add', params, 'by-position'))).toBe('{"jsonrpc":"2.0","method":"add","params":[1,2],"id":1}')
  })
})

const descriptor = (name?: string): Resolution<OpenRpcContentDescriptor> => ({ ok: true, value: { name } })
const example = (name: string | undefined, value: unknown): Resolution<OpenRpcExample> => ({ ok: true, value: { name, value } })

describe('exampleRequestParams', () => {
  it('exampleRequestParams_NamedExamples_MatchByNameInMethodOrder', () => {
    // Act
    const result = exampleRequestParams([descriptor('a'), descriptor('b')], [example('b', 2), example('a', 1)])

    // Assert
    expect(result).toEqual({ params: [{ name: 'a', value: 1 }, { name: 'b', value: 2 }], unresolved: [], external: [], conflicts: [] })
  })

  it('exampleRequestParams_UnnamedOrUnknownNames_MatchByPosition', () => {
    // Act
    const result = exampleRequestParams([descriptor('a'), descriptor('b')], [example(undefined, 1), example('other', 2)])

    // Assert
    expect(result.params).toEqual([{ name: 'a', value: 1 }, { name: 'b', value: 2 }])
  })

  it('exampleRequestParams_ExtraExampleParams_AreAppendedNotLost', () => {
    // Act
    const result = exampleRequestParams([descriptor('a')], [example('a', 1), example('z', 9), example(undefined, 7)])

    // Assert
    expect(result.params).toEqual([{ name: 'a', value: 1 }, { name: 'z', value: 9 }, { name: undefined, value: 7 }])
    expect(result.conflicts).toEqual([])
    expect(buildJsonRpcRequest('f', result.params).params).toEqual([1, 9, 7])
  })

  it('exampleRequestParams_NamedExampleAfterAnUnnamedOne_KeepsItsSlot', () => {
    // Act
    const result = exampleRequestParams([descriptor('a'), descriptor('b')], [example(undefined, 10), example('a', 20)])

    // Assert
    expect(result.params).toEqual([{ name: 'a', value: 20 }, { name: 'b' }])
    expect(result.conflicts).toEqual(['#1'])
    expect(buildJsonRpcRequest('f', result.params, 'by-position').params).toEqual([20])
  })

  it('exampleRequestParams_RepeatedNames_AreConflictsNotArguments', () => {
    // Act
    const result = exampleRequestParams(
      [descriptor('a')],
      [example('a', 1), example('z', 9), example('a', 3), example('z', 4)],
    )

    // Assert
    expect(result.params).toEqual([{ name: 'a', value: 1 }, { name: 'z', value: 9 }])
    expect(result.conflicts).toEqual(['a', 'z'])
    expect(buildJsonRpcRequest('f', result.params, 'by-name').params).toEqual({ a: 1, z: 9 })
  })

  it('exampleRequestParams_ExtraNamedLikeAPositionalSlot_IsAConflict', () => {
    // Arrange: the first method param cannot be resolved, so its slot takes the example param's own name.
    const unresolvedMethodParam: Resolution<OpenRpcContentDescriptor> = { ok: false, ref: '#/x', reason: 'missing' }

    // Act
    const result = exampleRequestParams([unresolvedMethodParam], [example('q', 1), example('q', 2)])

    // Assert
    expect(result.params).toEqual([{ name: 'q', value: 1 }])
    expect(result.conflicts).toEqual(['q'])
  })

  it('exampleRequestParams_SameNameForTwoUnresolvedMethodParams_IsAConflict', () => {
    // Arrange: neither method param can be resolved, so each slot would take the example param's own name.
    const unresolvedMethodParam: Resolution<OpenRpcContentDescriptor> = { ok: false, ref: '#/x', reason: 'missing' }

    // Act
    const result = exampleRequestParams([unresolvedMethodParam, unresolvedMethodParam], [example('q', 1), example('q', 2), example('r', 3)])

    // Assert
    expect(result.params).toEqual([{ name: 'q', value: 1 }, { name: undefined }, { name: 'r', value: 3 }])
    expect(result.conflicts).toEqual(['q'])
    expect(buildJsonRpcRequest('f', result.params, 'by-name').params).toEqual({ q: 1, r: 3 })
  })

  it('exampleRequestParams_MissingExampleValue_LeavesTheParamUngiven', () => {
    // Act
    const result = exampleRequestParams([descriptor('a'), descriptor('b')], [example('b', 2)])

    // Assert
    expect(result.params).toEqual([{ name: 'a' }, { name: 'b', value: 2 }])
    expect(buildJsonRpcRequest('f', result.params, 'by-position').params).toEqual([null, 2])
  })

  it('exampleRequestParams_UnresolvedAndExternal_AreReported', () => {
    // Arrange
    const unresolvedMethodParam: Resolution<OpenRpcContentDescriptor> = { ok: false, ref: '#/x', reason: 'missing' }

    // Act
    const result = exampleRequestParams(
      [unresolvedMethodParam, descriptor('b')],
      [
        { ok: false, ref: '#/components/examples/Gone', reason: 'missing' },
        { ok: true, value: { name: 'b', externalValue: 'https://example.com/b.json' } },
        { ok: true, value: { externalValue: 'https://example.com/c.json' } },
      ],
    )

    // Assert
    expect(result.unresolved).toEqual(['#/components/examples/Gone'])
    expect(result.external).toEqual(['b', 'https://example.com/c.json'])
    expect(result.params).toEqual([{ name: undefined }, { name: 'b' }])
    expect(buildJsonRpcRequest('f', result.params, 'either').params).toEqual({})
  })
})
