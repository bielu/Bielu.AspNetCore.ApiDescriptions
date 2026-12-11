import { describe, expect, it } from 'vitest'
import {
  componentOf,
  describeUnresolved,
  isReference,
  MAX_CHAIN,
  methodEntries,
  resolveList,
  resolveMethod,
  resolveRef,
  resolveValue,
  type ResolvedMethod,
} from '../src/helpers/resolve'
import calculator from './fixtures/calculator.openrpc.json'
import refs from './fixtures/refs.openrpc.json'

const method = (document: { methods: unknown[] }, index: number): ResolvedMethod => {
  const resolution = resolveMethod(document, document.methods[index])
  if (!resolution.ok) {
    throw new Error(`method ${index} did not resolve: ${resolution.ref}`)
  }
  return resolution.value
}

describe('resolveRef', () => {
  it('resolveRef_InternalRef_ReturnsTargetWithRef', () => {
    // Act
    const resolution = resolveRef(calculator, '#/components/schemas/Statistics')

    // Assert
    expect(resolution).toEqual({ ok: true, value: calculator.components.schemas.Statistics, ref: '#/components/schemas/Statistics' })
  })

  it('resolveRef_RefToRefChain_FollowsToTheEnd', () => {
    // Act
    const resolution = resolveRef(refs, '#/components/contentDescriptors/AliasedAge')

    // Assert
    expect(resolution.ok && resolution.value).toEqual(refs.components.contentDescriptors.Age)
    expect(resolution.ok && resolution.ref).toBe('#/components/contentDescriptors/AliasedAge')
  })

  it('resolveRef_Cycle_IsUnresolvedAsCycle', () => {
    // Act
    const resolution = resolveRef(refs, '#/components/contentDescriptors/Loop')

    // Assert
    expect(resolution).toEqual({ ok: false, ref: '#/components/contentDescriptors/Loop', reason: 'cycle' })
  })

  it('resolveRef_SelfReference_IsUnresolvedAsCycle', () => {
    // Arrange
    const document = { components: { schemas: { A: { $ref: '#/components/schemas/A' } } } }

    // Act / Assert
    expect(resolveRef(document, '#/components/schemas/A')).toMatchObject({ ok: false, reason: 'cycle' })
  })

  it('resolveRef_LongChainWithoutACycle_IsUnresolvedAsLimitNotCycle', () => {
    // Arrange: S0 → S1 → … → S<length - 1>, the last one a plain schema.
    const chain = (length: number) => {
      const schemas: Record<string, unknown> = { [`S${length - 1}`]: { type: 'string' } }
      for (let index = 0; index < length - 1; index++) {
        schemas[`S${index}`] = { $ref: `#/components/schemas/S${index + 1}` }
      }
      return { components: { schemas } }
    }

    // Act / Assert: a chain of MAX_CHAIN references is followed; one longer stops at the limit.
    expect(resolveRef(chain(MAX_CHAIN), '#/components/schemas/S0')).toMatchObject({ ok: true, value: { type: 'string' } })
    expect(resolveRef(chain(MAX_CHAIN + 1), '#/components/schemas/S0')).toEqual({ ok: false, ref: '#/components/schemas/S0', reason: 'limit' })
  })

  it('resolveRef_ExternalRef_IsUnresolvedAsExternal', () => {
    // Act / Assert
    expect(resolveRef(refs, 'https://example.com/schemas/users.json')).toEqual({
      ok: false,
      ref: 'https://example.com/schemas/users.json',
      reason: 'external',
    })
    expect(resolveRef(refs, 'other.json#/components/schemas/User')).toMatchObject({ ok: false, reason: 'external' })
  })

  it('resolveRef_ChainEndingOutside_IsUnresolvedAsExternal', () => {
    // Arrange
    const document = { components: { schemas: { A: { $ref: 'other.json#/B' } } } }

    // Act / Assert
    expect(resolveRef(document, '#/components/schemas/A')).toEqual({ ok: false, ref: '#/components/schemas/A', reason: 'external' })
  })

  it('resolveRef_MissingTarget_IsUnresolvedAsMissing', () => {
    // Act / Assert
    expect(resolveRef(refs, '#/components/errors/Missing')).toEqual({ ok: false, ref: '#/components/errors/Missing', reason: 'missing' })
    expect(resolveRef(refs, '#/components/toString')).toMatchObject({ ok: false, reason: 'missing' })
    expect(resolveRef(undefined, '#/a')).toMatchObject({ ok: false, reason: 'missing' })
  })

  it('resolveRef_EscapedAndArraySegments_AreDecoded', () => {
    // Arrange
    const document = { components: { schemas: { 'a/b': { type: 'string' }, 'c~d': { type: 'number' }, 'e f': { type: 'null' } } }, list: ['x'] }

    // Act / Assert
    expect(resolveRef(document, '#/components/schemas/a~1b')).toMatchObject({ ok: true, value: { type: 'string' } })
    expect(resolveRef(document, '#/components/schemas/c~0d')).toMatchObject({ ok: true, value: { type: 'number' } })
    expect(resolveRef(document, '#/components/schemas/e%20f')).toMatchObject({ ok: true, value: { type: 'null' } })
    expect(resolveRef(document, '#/list/0')).toMatchObject({ ok: true, value: 'x' })
    expect(resolveRef(document, '#/components/schemas/%E0')).toMatchObject({ ok: false, reason: 'missing' })
    expect(resolveRef(document, '#')).toMatchObject({ ok: true, value: document })
  })
})

describe('resolveValue and resolveList', () => {
  it('resolveValue_InlineObject_ReturnsItWithoutRef', () => {
    // Act / Assert
    expect(resolveValue(refs, { name: 'x' })).toEqual({ ok: true, value: { name: 'x' } })
    expect(resolveValue(refs, 5)).toEqual({ ok: true, value: {} })
  })

  it('resolveValue_RefToNonObject_IsMissing', () => {
    // Act / Assert
    expect(resolveValue(refs, { $ref: '#/openrpc' })).toEqual({ ok: false, ref: '#/openrpc', reason: 'missing' })
  })

  it('resolveList_NotAnArray_IsEmpty', () => {
    // Act / Assert
    expect(resolveList(refs, undefined)).toEqual([])
    expect(resolveList(refs, [{ $ref: '#/components/tags/users' }])).toEqual([
      { ok: true, value: refs.components.tags.users, ref: '#/components/tags/users' },
    ])
  })

  it('isReference_OnlyObjectsWithStringRef', () => {
    // Act / Assert
    expect(isReference({ $ref: '#/a' })).toBe(true)
    expect(isReference({ $ref: 1 })).toBe(false)
    expect(isReference([])).toBe(false)
    expect(isReference(null)).toBe(false)
  })
})

describe('resolveMethod', () => {
  it('resolveMethod_CalculatorMethod_ResolvesInlineParts', () => {
    // Act
    const add = method(calculator, 0)

    // Assert
    expect(add.name).toBe('add')
    expect(add.paramStructure).toBe('either')
    expect(add.deprecated).toBe(false)
    expect(add.tags).toEqual([{ ok: true, value: { name: 'calculator' } }])
    expect(add.params.map((param) => param.ok && param.value.name)).toEqual(['a', 'b'])
    expect(add.result).toMatchObject({ ok: true, value: { name: 'result' } })
    expect(add.servers).toEqual(calculator.servers)
    expect(add.serversOverridden).toBe(false)
    expect(add.errors).toEqual([])
    expect(add.links).toEqual([])
    expect(add.examples).toEqual([])
  })

  it('resolveMethod_CalculatorSummarize_KeepsParamStructureAndSchemaRef', () => {
    // Act
    const summarize = method(calculator, 3)
    const divide = method(calculator, 2)

    // Assert
    expect(summarize.paramStructure).toBe('by-name')
    expect(summarize.result).toMatchObject({ ok: true, value: { schema: { $ref: '#/components/schemas/Statistics' } } })
    expect(divide.errors).toEqual([{ ok: true, value: { code: 1, message: 'Division by zero.' } }])
  })

  it('resolveMethod_MethodLevelRef_ResolvesTheMethodAndKeepsTheRef', () => {
    // Act
    const resolution = resolveMethod(refs, refs.methods[0])

    // Assert
    expect(resolution.ok).toBe(true)
    if (resolution.ok) {
      expect(resolution.ref).toBe('#/components/methods/getUser')
      expect(resolution.value.name).toBe('getUser')
      expect(resolution.value.examples[0]).toMatchObject({ ok: true, value: { name: 'byId', result: { ok: true } } })
    }
  })

  it('resolveMethod_EveryRefKind_ResolvesInPlace', () => {
    // Act
    const create = method(refs, 1)

    // Assert
    expect(create.deprecated).toBe(true)
    expect(create.paramStructure).toBe('by-name')
    expect(create.tags).toEqual([{ ok: true, value: { name: 'users', description: 'User management.' }, ref: '#/components/tags/users' }])
    expect(create.params).toEqual([
      { ok: true, value: refs.components.contentDescriptors.UserName, ref: '#/components/contentDescriptors/UserName' },
      { ok: true, value: refs.components.contentDescriptors.Age, ref: '#/components/contentDescriptors/AliasedAge' },
    ])
    expect(create.result).toMatchObject({ ok: true, ref: '#/components/contentDescriptors/UserResult' })
    expect(create.errors).toEqual([{ ok: true, value: refs.components.errors.Conflict, ref: '#/components/errors/Conflict' }])
    expect(create.links).toEqual([{ ok: true, value: refs.components.links.GetCreatedUser, ref: '#/components/links/GetCreatedUser' }])
    const pairing = create.examples[0]!
    expect(pairing.ok && pairing.ref).toBe('#/components/examplePairings/CreateAda')
    expect(pairing.ok && pairing.value.params).toEqual([
      { ok: true, value: { name: 'name', value: 'Ada' }, ref: '#/components/examples/AdaName' },
      { ok: true, value: { name: 'age', value: 36 }, ref: '#/components/examples/AdaAge' },
    ])
    expect(pairing.ok && pairing.value.result).toMatchObject({ ok: true, ref: '#/components/examples/AdaUser' })
    expect(create.servers).toEqual([{ url: 'https://write.example.com/rpc', name: 'write', summary: 'The write replica.' }])
    expect(create.serversOverridden).toBe(true)
    expect(create.source['x-rate-limit']).toBe(10)
  })

  it('resolveMethod_CycleAndMissingRefs_StayInPlaceAsUnresolved', () => {
    // Act
    const list = method(refs, 2)

    // Assert
    expect(list.paramStructure).toBe('by-position')
    expect(list.params[0]).toEqual({ ok: false, ref: '#/components/contentDescriptors/Loop', reason: 'cycle' })
    expect(list.params[1]).toMatchObject({ ok: true, value: { name: 'limit' } })
    expect(list.errors).toEqual([{ ok: false, ref: '#/components/errors/Missing', reason: 'missing' }])
  })

  it('resolveMethod_NoResult_IsANotification', () => {
    // Act
    const notify = method(refs, 3)

    // Assert
    expect(notify.result).toBeUndefined()
    expect(notify.examples[0]).toMatchObject({ ok: true, value: { name: 'hello', result: undefined } })
  })

  it('resolveMethod_UnresolvableMethodRef_ReturnsUnresolved', () => {
    // Act / Assert
    expect(resolveMethod(refs, { $ref: '#/components/methods/nope' })).toEqual({
      ok: false,
      ref: '#/components/methods/nope',
      reason: 'missing',
    })
    expect(resolveMethod(refs, { $ref: 'https://example.com/methods.json#/ping' })).toMatchObject({ ok: false, reason: 'external' })
  })

  it('resolveMethod_UnresolvablePairingAndUnknownParamStructure_AreHandled', () => {
    // Arrange
    const document = {
      methods: [{ $ref: '#/components/methods/m' }],
      components: { methods: { m: { paramStructure: 'sideways', examples: [{ $ref: '#/nope' }], servers: [{ name: 'no url' }] } } },
    }

    // Act
    const resolved = method(document, 0)

    // Assert
    expect(resolved.name).toBe('m')
    expect(resolved.paramStructure).toBe('either')
    expect(resolved.examples).toEqual([{ ok: false, ref: '#/nope', reason: 'missing' }])
    expect(resolved.servers).toEqual([])
  })
})

describe('componentOf, methodEntries, describeUnresolved', () => {
  it('componentOf_ComponentRef_ReturnsGroupAndName', () => {
    // Act / Assert
    expect(componentOf('#/components/schemas/User')).toEqual({ group: 'schemas', name: 'User' })
    expect(componentOf('#/components/schemas/a~1b')).toEqual({ group: 'schemas', name: 'a/b' })
    expect(componentOf('#/components/schemas/User/properties/id')).toBeUndefined()
    expect(componentOf('https://example.com/x.json')).toBeUndefined()
  })

  it('methodEntries_SkipsWhatTheSidebarSkips', () => {
    // Act / Assert
    expect(methodEntries({ methods: [{ name: 'a' }, 1, { summary: 'no name' }, { $ref: '#/b' }] })).toEqual([{ name: 'a' }, { $ref: '#/b' }])
    expect(methodEntries(undefined)).toEqual([])
    expect(methodEntries(refs)).toHaveLength(4)
  })

  it('describeUnresolved_EachReason_HasASentence', () => {
    // Act / Assert
    expect(describeUnresolved('external')).toContain('outside this document')
    expect(describeUnresolved('cycle')).toContain('back to itself')
    expect(describeUnresolved('missing')).toContain('Nothing in the document')
    expect(describeUnresolved('limit')).toContain(`more than ${MAX_CHAIN} references`)
    expect(describeUnresolved('limit')).not.toContain('back to itself')
  })
})
