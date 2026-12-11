import { describe, expect, it } from 'vitest'
import { combinatorLabel, describeSchema, hasBody, MAX_NODES, showsTarget, type SchemaNode } from '../src/helpers/schema'
import { componentAnchor, documentIdFrom, extensionsOf, formatInline, formatJson, paramStructureText } from '../src/helpers/format'
import calculator from './fixtures/calculator.openrpc.json'
import refs from './fixtures/refs.openrpc.json'

describe('describeSchema', () => {
  it('describeSchema_PlainTypes_ReadAsTheirType', () => {
    // Act / Assert
    expect(describeSchema(calculator, { type: 'number' })).toMatchObject({ type: 'number', details: [], properties: [] })
    expect(describeSchema(calculator, { type: ['number', 'null'] }).type).toBe('number | null')
    const numbers = describeSchema(calculator, { type: 'array', items: { type: 'number' } })
    expect(numbers.type).toBe('number[]')
    expect(numbers.items).toBeUndefined()
    expect(describeSchema(calculator, true).type).toBe('any')
    expect(describeSchema(calculator, false).type).toBe('never')
    expect(describeSchema(calculator, 'nonsense').type).toBeUndefined()
  })

  it('describeSchema_Details_ListFormatEnumAndBounds', () => {
    // Act
    const node = describeSchema(undefined, {
      type: 'integer',
      title: 'Count',
      format: 'int64',
      enum: [1, 2],
      const: 1,
      default: 1,
      minimum: 0,
      exclusiveMinimum: -1,
      maximum: 9,
      exclusiveMaximum: 10,
      multipleOf: 1,
      minLength: 1,
      maxLength: 2,
      pattern: '^a$',
      minItems: 0,
      maxItems: 3,
      uniqueItems: true,
      readOnly: true,
      writeOnly: true,
      deprecated: true,
      description: 'A count.',
    })

    // Assert
    expect(node.title).toBe('Count')
    expect(node.description).toBe('A count.')
    expect(node.deprecated).toBe(true)
    expect(node.details).toEqual([
      'int64',
      'one of 1, 2',
      'const 1',
      'default 1',
      '≥ 0',
      '> -1',
      '≤ 9',
      '< 10',
      'multiple of 1',
      'min length 1',
      'max length 2',
      'pattern "^a$"',
      'min items 0',
      'max items 3',
      'unique items',
      'read-only',
      'write-only',
    ])
  })

  it('describeSchema_ObjectWithRequired_ListsPropertiesInOrder', () => {
    // Act
    const node = describeSchema(calculator, calculator.components.schemas.Statistics)

    // Assert
    expect(node.type).toBe('object')
    expect(node.properties.map((property) => [property.name, property.required, property.node.type])).toEqual([
      ['count', true, 'integer'],
      ['min', true, 'number | null'],
      ['max', true, 'number | null'],
      ['mean', true, 'number | null'],
    ])
    expect(hasBody(node)).toBe(true)
  })

  it('describeSchema_ComponentRef_LinksToTheComponentAndExpandsIt', () => {
    // Act
    const node = describeSchema(calculator, { $ref: '#/components/schemas/Statistics' }, 'v1')

    // Assert
    expect(node.reference).toEqual({
      ref: '#/components/schemas/Statistics',
      name: 'Statistics',
      anchor: 'v1/components/schemas/Statistics',
      unresolved: undefined,
    })
    expect(node.target?.properties).toHaveLength(4)
    expect(hasBody(node)).toBe(true)
  })

  it('describeSchema_WithoutDocumentId_HasNoAnchor', () => {
    // Act / Assert
    expect(describeSchema(calculator, { $ref: '#/components/schemas/Statistics' }).reference?.anchor).toBeUndefined()
  })

  it('describeSchema_RecursiveSchema_EndsAtTheLink', () => {
    // Act
    const user = describeSchema(refs, { $ref: '#/components/schemas/User' }, 'v1')

    // Assert
    const friends = user.target!.properties.find((property) => property.name === 'friends')!.node
    expect(friends.type).toBe('array')
    expect(friends.items?.reference?.anchor).toBe('v1/components/schemas/User')
    expect(friends.items?.target).toBeUndefined()
    const address = user.target!.properties.find((property) => property.name === 'address')!.node
    expect(address.target?.properties.map((property) => property.name)).toEqual(['street', 'city'])
    const role = user.target!.properties.find((property) => property.name === 'role')!.node
    expect(role.details).toEqual(['one of "admin", "member"'])
  })

  it('describeSchema_Combinators_ListOptions', () => {
    // Act
    const contact = describeSchema(refs, refs.components.schemas.User).properties.find((property) => property.name === 'contact')!.node

    // Assert
    expect(contact.combinators).toHaveLength(1)
    expect(contact.combinators[0]!.keyword).toBe('oneOf')
    expect(contact.combinators[0]!.options.map((option) => option.details)).toEqual([['email'], ['phone']])
    expect(describeSchema(undefined, { anyOf: [{}], allOf: [{}] }).combinators.map((combinator) => combinator.keyword)).toEqual([
      'anyOf',
      'allOf',
    ])
  })

  it('describeSchema_UnresolvedRefs_AreMarkedWithTheirReason', () => {
    // Act / Assert
    expect(describeSchema(refs, { $ref: 'https://example.com/schemas/users.json' }, 'v1').reference).toEqual({
      ref: 'https://example.com/schemas/users.json',
      name: undefined,
      anchor: undefined,
      unresolved: 'external',
    })
    expect(describeSchema(refs, { $ref: '#/components/schemas/Nope' }, 'v1').reference).toMatchObject({
      name: 'Nope',
      anchor: undefined,
      unresolved: 'missing',
    })
  })

  it('describeSchema_RefOutsideSchemas_ExpandsWithoutAnchor', () => {
    // Act
    const node = describeSchema(refs, { $ref: '#/components/contentDescriptors/Age/schema' }, 'v1')

    // Assert
    expect(node.reference).toMatchObject({ name: undefined, anchor: undefined, unresolved: undefined })
    expect(node.target?.type).toBe('integer')
    expect(hasBody(node)).toBe(true)
  })

  it('describeSchema_ArrayOfObjects_KeepsItems', () => {
    // Act
    const node = describeSchema(undefined, { items: { type: 'object', properties: { a: { type: 'string' } } } })

    // Assert
    expect(node.type).toBe('array')
    expect(node.items?.properties[0]?.name).toBe('a')
  })

  it('describeSchema_VeryDeepSchema_StopsDescribing', () => {
    // Arrange
    let schema: Record<string, unknown> = { type: 'string' }
    for (let index = 0; index < 20; index++) {
      schema = { type: 'object', properties: { next: schema } }
    }

    // Act
    let node = describeSchema(undefined, schema)
    let depth = 0
    while (node.properties[0]) {
      node = node.properties[0].node
      depth++
    }

    // Assert
    expect(depth).toBe(9)
  })

  it('describeSchema_NullableArray_KeepsItsItems', () => {
    // Act
    const strings = describeSchema(undefined, { type: ['array', 'null'], items: { type: 'string' } })
    const objects = describeSchema(undefined, { type: ['null', 'array'], items: { type: 'object', properties: { a: { type: 'number' } } } })
    const nullableItems = describeSchema(undefined, { type: 'array', items: { type: ['string', 'null'] } })

    // Assert
    expect(strings.type).toBe('string[] | null')
    expect(strings.items).toBeUndefined()
    expect(objects.type).toBe('null | array')
    expect(objects.items?.properties[0]?.name).toBe('a')
    expect(nullableItems.type).toBe('(string | null)[]')
    const notAnArray = describeSchema(undefined, { type: 'string', items: { type: 'number' } })
    expect(notAnArray.type).toBe('string')
    expect(notAnArray.items).toBeUndefined()
  })

  it('describeSchema_AnnotatedItems_AreKeptRatherThanShortened', () => {
    // Act
    const node = describeSchema(undefined, { type: 'array', items: { type: 'string', title: 'Label', deprecated: true } })

    // Assert
    expect(node.type).toBe('array')
    expect(node.items).toMatchObject({ type: 'string', title: 'Label', deprecated: true })
  })

  it('describeSchema_RefPastTheDepthLimit_KeepsItsReferenceAndMarker', () => {
    // Arrange: nine nested objects, the last property a reference.
    const document = { components: { schemas: { Leaf: { type: 'object', properties: { x: { type: 'string' } } } } } }
    const nest = (leaf: unknown) => {
      let schema = leaf
      for (let index = 0; index < 9; index++) {
        schema = { type: 'object', properties: { next: schema } }
      }
      return schema
    }
    const leafOf = (node: SchemaNode) => {
      while (node.properties[0]) {
        node = node.properties[0].node
      }
      return node
    }

    // Act
    const external = leafOf(describeSchema(document, nest({ $ref: 'https://example.com/leaf.json' })))
    const internal = leafOf(describeSchema(document, nest({ $ref: '#/components/schemas/Leaf' }), 'v1'))

    // Assert
    expect(external.reference).toMatchObject({ ref: 'https://example.com/leaf.json', unresolved: 'external' })
    expect(internal.reference).toMatchObject({ name: 'Leaf', anchor: 'v1/components/schemas/Leaf' })
    expect(internal.target).toBeUndefined()
  })

  it('describeSchema_HugeTreeFromASmallDocument_StopsAtTheNodeBudget', () => {
    // Arrange: S0, S1 and S2 have 50 properties each referencing the next schema; S3 has 50 strings. Described in
    // full, a reference to S0 would be millions of nodes.
    const properties = (value: unknown) => Object.fromEntries(Array.from({ length: 50 }, (_, index) => [`p${index}`, value]))
    const schemas: Record<string, unknown> = { S3: { type: 'object', properties: properties({ type: 'string' }) } }
    for (const index of [2, 1, 0]) {
      schemas[`S${index}`] = { type: 'object', properties: properties({ $ref: `#/components/schemas/S${index + 1}` }) }
    }
    const nodes: SchemaNode[] = []
    const collect = (node: SchemaNode) => {
      nodes.push(node)
      node.properties.forEach((property) => collect(property.node))
      if (node.target) collect(node.target)
      if (node.items) collect(node.items)
      node.combinators.forEach((combinator) => combinator.options.forEach(collect))
    }

    // Act
    collect(describeSchema({ components: { schemas } }, { $ref: '#/components/schemas/S0' }))

    // Assert
    // Past the budget, each of the four objects still being described adds at most its remaining properties.
    expect(nodes.length).toBeLessThanOrEqual(MAX_NODES + 4 * 50)
    const truncated = nodes.filter((node) => node.truncated)
    expect(truncated.length).toBeGreaterThan(0)
    expect(truncated.every((node) => !node.target && node.properties.length === 0)).toBe(true)
  })

  it('showsTarget_ReferencedPrimitive_UnfoldsOnlyWhenItSaysMore', () => {
    // Arrange
    const document = {
      components: {
        schemas: {
          Limit: { type: 'integer', minimum: 1, maximum: 10, description: 'Limit' },
          Name: { type: 'string' },
          Old: { type: 'string', deprecated: true },
        },
      },
    }
    const targetOf = (name: string) => describeSchema(document, { $ref: `#/components/schemas/${name}` }).target!

    // Act / Assert
    expect(showsTarget(targetOf('Limit'))).toBe(true)
    expect(showsTarget(targetOf('Old'))).toBe(true)
    expect(showsTarget(targetOf('Name'))).toBe(false)
  })

  it('combinatorLabel_EachKeyword_ReadsAsWords', () => {
    // Act / Assert
    expect(combinatorLabel('oneOf')).toBe('One of')
    expect(combinatorLabel('anyOf')).toBe('Any of')
    expect(combinatorLabel('allOf')).toBe('All of')
  })
})

describe('format helpers', () => {
  it('documentIdFrom_ComponentsEntry_StripsTheSuffix', () => {
    // Act / Assert
    expect(documentIdFrom([{ id: 'calc/components', title: 'Components', kind: 'components' }])).toBe('calc')
    expect(documentIdFrom([{ id: 'calc/method/add', title: 'add', kind: 'method' }])).toBeUndefined()
  })

  it('componentAnchor_BuildsTheComponentSectionId', () => {
    // Act / Assert
    expect(componentAnchor('v1', 'schemas', 'User')).toBe('v1/components/schemas/User')
  })

  it('paramStructureText_EachStructure_ExplainsTheCall', () => {
    // Act / Assert
    expect(paramStructureText('by-name')).toContain('by name')
    expect(paramStructureText('by-position')).toContain('by position')
    expect(paramStructureText('either')).toContain('or by position')
  })

  it('formatJson_AndFormatInline_RenderValues', () => {
    // Act / Assert
    expect(formatJson({ a: 1 })).toBe('{\n  "a": 1\n}')
    expect(formatJson(undefined)).toBe('')
    expect(formatInline('text')).toBe('text')
    expect(formatInline({ a: 1 })).toBe('{"a":1}')
    expect(formatInline(undefined)).toBe('undefined')
  })

  it('extensionsOf_KeepsAuthorExtensionsOnly', () => {
    // Act / Assert
    expect(extensionsOf({ name: 'a', 'x-one': 1, 'x-scalar-url': 'u' })).toEqual([['x-one', 1]])
    expect(extensionsOf([1])).toEqual([])
    expect(extensionsOf(null)).toEqual([])
  })
})
