import { describe, expect, it } from 'vitest'
import { checkCriterion, evaluateExpression, fillIn, type RunScope } from '../src/evaluate'
import type { ArazzoCriterion } from '@bielu/scalar-arazzo/types'

const scopeWith = (overrides: Partial<RunScope> = {}): RunScope => ({
  document: {
    arazzo: '1.1.0',
    $self: 'https://docs.test/arazzo.json',
    sourceDescriptions: [{ name: 'shop', url: '/openapi.json', type: 'openapi' }],
    components: { parameters: { 'page.size': { name: 'size', value: 20 } } },
  },
  inputs: { username: 'ada', 'order.id': 'dotted', nested: { list: [{ sku: 'A' }, { sku: 'B' }] }, zero: 0, nothing: null },
  outputs: { total: 12 },
  steps: { login: { outputs: { token: 't0k', 'order.id': 42, body: { 'a/b': 1, 'm~n': 2, items: [{ id: 'first' }] } } } },
  workflows: { checkout: { inputs: { 'cart.id': 'c1' }, outputs: { 'order.id': 'o1', order: { id: 'nested' } } } },
  exchange: {
    url: 'https://api.test/orders?q=1',
    method: 'POST',
    statusCode: 201,
    request: { header: { Accept: 'application/json' }, query: { 'page.size': 5 }, path: { id: 7 }, body: { user: { uuid: 'u1' } } },
    response: { header: { 'x-request-id': 'r1', 'x-count': '10' }, body: { status: 'Placed', count: 3, items: [{ id: 'i0' }], data: null } },
    message: { header: { CorrelationId: 'c9' }, payload: { status: 'Reserved', lines: [{ sku: 'A' }] } },
  },
  ...overrides,
})

const value = (expression: string, scope = scopeWith()) => evaluateExpression(expression, scope)

const met = (condition: string, scope = scopeWith()) => checkCriterion({ condition }, scope)

describe('evaluateExpression', () => {
  it.each([
    ['$url', 'https://api.test/orders?q=1'],
    ['$method', 'POST'],
    ['$statusCode', 201],
    ['$self', 'https://docs.test/arazzo.json'],
    ['$request.header.accept', 'application/json'],
    ['$request.query.page.size', 5],
    ['$request.path.id', 7],
    ['$request.body', { user: { uuid: 'u1' } }],
    ['$request.body#/user/uuid', 'u1'],
    ['$response.header.X-Request-Id', 'r1'],
    ['$response.body#/status', 'Placed'],
    ['$response.body#/items/0/id', 'i0'],
    ['$message.header.correlationid', 'c9'],
    ['$message.header', { CorrelationId: 'c9' }],
    ['$message.payload', { status: 'Reserved', lines: [{ sku: 'A' }] }],
    ['$message.payload#/lines/0/sku', 'A'],
    ['$inputs.username', 'ada'],
    ['$inputs.zero', 0],
    ['$inputs.nothing', null],
    ['$outputs.total', 12],
    ['$steps.login.outputs.token', 't0k'],
    ['$workflows.checkout.outputs', { 'order.id': 'o1', order: { id: 'nested' } }],
    ['$workflows.checkout.inputs.cart.id', 'c1'],
    ['$components.parameters.page.size', { name: 'size', value: 20 }],
    ['$sourceDescriptions.shop.url', '/openapi.json'],
  ])('reads %s', (expression, expected) => {
    // Act
    const result = value(expression)

    // Assert
    expect(result).toEqual(expected)
  })

  it.each([
    ['$inputs.order.id', 'dotted'],
    ['$steps.login.outputs.order.id', 42],
    ['$workflows.checkout.outputs.order.id', 'o1'],
  ])('reads a name with dots as one name: %s', (expression, expected) => {
    // Act
    const result = value(expression)

    // Assert: the grammar's names may hold dots, so the whole name wins over a path.
    expect(result).toBe(expected)
  })

  it('reads a name that ends in a dot, also in a condition', () => {
    // Arrange
    const scope = scopeWith({ inputs: { 'decision.': 'reject' } })

    // Act
    const results = [value('$inputs.decision.', scope), met("$inputs.decision. == 'reject'", scope).met]

    // Assert
    expect(results).toEqual(['reject', true])
  })

  it('reads a property path and an index into a value, which conditions may use', () => {
    // Act
    const results = ['$inputs.nested.list[1].sku', '$response.body.count', '$response.body.items[0].id', '$message.payload.lines[0].sku'].map((expression) => value(expression))

    // Assert
    expect(results).toEqual(['B', 3, 'i0', 'A'])
  })

  it('indexes a body that is a list itself', () => {
    // Arrange
    const scope = scopeWith({ exchange: { response: { body: [{ id: 'x' }, { id: 'y' }] } } })

    // Act
    const result = value('$response.body[1].id', scope)

    // Assert
    expect(result).toBe('y')
  })

  it('follows a JSON Pointer with escapes, and has no value for one that leads nowhere', () => {
    // Act
    const results = ['a~1b', 'm~0n', 'items/0/id', 'items/7/id', 'missing/deeper', 'items/length'].map((path) => value(`$steps.login.outputs.body#/${path}`))

    // Assert
    expect(results).toEqual([1, 2, 'first', undefined, undefined, undefined])
  })

  it('has no value for a pointer that is not one', () => {
    // Act: RFC 6901 pointers start with a slash; the whole body is not what was asked for.
    const result = value('$response.body#status')

    // Assert
    expect(result).toBeUndefined()
  })

  it.each([
    '$steps.unknown.outputs.token',
    '$workflows.unknown.outputs.x',
    '$response.header.missing',
    '$sourceDescriptions.other.url',
    '$nonsense.x',
  ])('has no value for %s', (expression) => {
    // Act
    const result = value(expression)

    // Assert
    expect(result).toBeUndefined()
  })

  it('has no value for the exchange before there is one', () => {
    // Arrange
    const scope = scopeWith({ exchange: undefined })

    // Act
    const results = ['$url', '$method', '$statusCode', '$request.body', '$response.header.a', '$message.payload'].map((expression) => value(expression, scope))

    // Assert
    expect(results).toEqual(Array(6).fill(undefined))
  })

  it.each([
    '$inputs.constructor',
    '$inputs.__proto__',
    '$outputs.toString',
    '$steps.constructor',
    '$steps.__proto__',
    '$steps.constructor.name',
    '$steps.login.outputs.constructor',
    '$workflows.constructor',
    '$workflows.__proto__',
    '$components.constructor',
    '$components.__proto__',
    '$response.body.constructor',
    '$response.body#/constructor/name',
    '$response.header.constructor',
    '$request.constructor',
  ])('does not read the object prototype: %s', (expression) => {
    // Act
    const result = value(expression)

    // Assert
    expect(result).toBeUndefined()
  })
})

describe('fillIn', () => {
  it('keeps the type of a string that is one expression', () => {
    // Act
    const results = ['$statusCode', '$response.body#/items', '$inputs.nothing', '{$statusCode}'].map((text) => fillIn(text, scopeWith()))

    // Assert: in braces it is embedded in a string, so it becomes text.
    expect(results).toEqual([201, [{ id: 'i0' }], null, '201'])
  })

  it('replaces embedded expressions by their text', () => {
    // Act
    const results = [
      'Bearer {$steps.login.outputs.token}',
      'https://{$inputs.username}.test/{$steps.login.outputs.order.id}/status',
      'body: {$response.body#/items}, nothing: {$inputs.nothing}',
    ].map((text) => fillIn(text, scopeWith()))

    // Assert
    expect(results).toEqual(['Bearer t0k', 'https://ada.test/42/status', 'body: [{"id":"i0"}], nothing: null'])
  })

  it.each(['$5.00', 'costs $5.00', '{$5.00}', '{not an expression}', 'plain', '$', '', '{"a": 1}'])('leaves the literal %j alone', (literal) => {
    // Arrange
    const missing: string[] = []

    // Act
    const result = fillIn(literal, scopeWith(), missing)

    // Assert
    expect(result).toBe(literal)
    expect(missing).toEqual([])
  })

  it('fills in objects and lists all the way down, and leaves other values as they are', () => {
    // Arrange
    const payload = { user: '$inputs.username', lines: [{ qty: 2, id: '$steps.login.outputs.order.id' }], gift: false, note: null }

    // Act
    const result = fillIn(payload, scopeWith())

    // Assert
    expect(result).toEqual({ user: 'ada', lines: [{ qty: 2, id: 42 }], gift: false, note: null })
    expect(payload.user).toBe('$inputs.username')
  })

  it('collects the expressions that have no value', () => {
    // Arrange
    const missing: string[] = []

    // Act
    const result = fillIn({ a: '$inputs.gone', b: 'x{$steps.gone.outputs.y}', c: '$inputs.username' }, scopeWith(), missing)

    // Assert
    expect(result).toEqual({ a: undefined, b: 'x', c: 'ada' })
    expect(missing).toEqual(['$inputs.gone', '$steps.gone.outputs.y'])
  })

  it('applies Selector Objects', () => {
    // Arrange
    const context = '$inputs.nested'

    // Act
    const results = [
      { context, selector: '$.list[0].sku', type: 'jsonpath' },
      { context, selector: '$.list[*].sku', type: { type: 'jsonpath', version: 'rfc9535' } },
      { context, selector: '/list/1/sku', type: 'jsonpointer' },
      { context, selector: '', type: 'jsonpointer' },
    ].map((selector) => fillIn(selector, scopeWith()))

    // Assert
    expect(results).toEqual(['A', ['A', 'B'], 'B', { list: [{ sku: 'A' }, { sku: 'B' }] }])
  })

  it('reports a Selector Object that selects nothing', () => {
    // Arrange
    const missing: string[] = []

    // Act
    const result = fillIn({ context: '$inputs.nested', selector: '$.gone', type: 'jsonpath' }, scopeWith(), missing)

    // Assert
    expect(result).toBeUndefined()
    expect(missing).toEqual(['$inputs.nested $.gone'])
  })

  it('has no value, rather than an error, for a Selector Object whose context has none', () => {
    // Act
    const results = ['jsonpath', 'jsonpointer'].map((type) => fillIn({ context: '$inputs.gone', selector: type === 'jsonpath' ? '$.a' : '/a', type }, scopeWith()))

    // Assert
    expect(results).toEqual([undefined, undefined])
  })

  it('throws on an XPath selector over a value that is not XML', () => {
    // Act
    const act = () => fillIn({ context: '$response.body', selector: '/a/b', type: { type: 'xpath', version: 'xpath-30' } }, scopeWith())

    // Assert
    expect(act).toThrow('An XPath expression needs XML')
  })
})

describe('checkCriterion: simple', () => {
  it.each([
    ['$statusCode == 201', true],
    ['$statusCode != 201', false],
    ['$statusCode >= 200 && $statusCode < 300', true],
    ['$statusCode > 201 || $statusCode <= 200', false],
    ['$response.body.count > 2', true],
    ['true || false && false', true],
    ['(true || false) && false', false],
    ['!false && true', true],
    ['!(true && false)', true],
    ['!!true', true],
    ['!$inputs.gone', true],
    ['$statusCode==201&&!($method==\'GET\')', true],
    ['-1 < 0', true],
    ['1.5e2 == 150', true],
    ['true', true],
    ['false', false],
    ['null', false],
    ['$response.body', true],
  ])('%s is %s', (condition, expected) => {
    // Act
    const result = met(condition)

    // Assert
    expect(result).toEqual({ condition, met: expected })
  })

  it.each([
    ["$response.body#/status == 'placed'", true],
    ["$response.body#/status == 'PLACED'", true],
    ["$response.body#/status != 'placed'", false],
    ["'it''s' == 'IT''S'", true],
    ["'a && b' == 'A && B'", true],
    ["'' == ''", true],
    ["'b' > 'A'", true],
  ])('compares strings without regard to case: %s is %s', (condition, expected) => {
    // Act
    const result = met(condition)

    // Assert
    expect(result).toEqual({ condition, met: expected })
  })

  it.each([
    ['$response.header.x-count == 10', true],
    ['$response.header.X-Count > 9', true],
    ['9 < $response.header.x-count', true],
    ["$statusCode == '201'", true],
    // Both are text, but `>` is a numeric operator: 10 is more than 9.
    ["$response.header.x-count > '9'", true],
    ["$statusCode == 'abc'", false],
    ["$statusCode != 'abc'", true],
  ])('compares numbers with numeric strings: %s is %s', (condition, expected) => {
    // Act
    const result = met(condition)

    // Assert
    expect(result).toEqual({ condition, met: expected })
  })

  it.each([
    ['$response.body.data == null', true],
    ['$response.body.data != null', false],
    ['$response.body.status != null', true],
    ['$response.body.data == false', false],
    ['$response.body.data == 0', false],
    // `null` only equals itself: it is not a small number.
    ['$response.body.data < 5', false],
    ['$response.body.data >= 0', false],
    ['$inputs.gone <= 0', false],
  ])('compares with null: %s is %s', (condition, expected) => {
    // Act
    const result = met(condition)

    // Assert
    expect(result).toEqual({ condition, met: expected })
  })

  it.each([
    '',
    '$statusCode ==',
    '== 201',
    '($statusCode == 201',
    '$statusCode == 201)',
    '$statusCode = 201',
    '$statusCode == 201 201',
    "$method == 'POST",
    '$method == "POST"',
    'statusCode == 201',
    '$statusCode == 2xx',
    // Not a Runtime Expression: read as one without a value, this would hold.
    '$status != 500',
    '$5 == null',
  ])('does not meet the malformed condition %j, and says why', (condition) => {
    // Act
    const result = met(condition)

    // Assert
    expect(result.met).toBe(false)
    expect(result.error).toBeTruthy()
  })
})

describe('checkCriterion: regex, jsonpath and other types', () => {
  const check = (criterion: ArazzoCriterion, body?: unknown) =>
    checkCriterion(criterion, scopeWith(body === undefined ? {} : { exchange: { response: { body } } }))

  it('matches a regex against the text of the context', () => {
    // Act
    const results = [
      check({ context: '$statusCode', condition: '^2\\d{2}$', type: 'regex' }),
      check({ context: '$statusCode', condition: '^4', type: 'regex' }),
      check({ context: '$response.body', condition: '"status":"Placed"', type: 'regex' }),
    ]

    // Assert
    expect(results.map((result) => result.met)).toEqual([true, false, true])
    expect(results.every((result) => result.error === undefined)).toBe(true)
  })

  it('meets a JSONPath criterion when the query selects something', () => {
    // Act
    const results = [
      check({ context: '$response.body', condition: '$.items[*]', type: 'jsonpath' }),
      check({ context: '$response.body', condition: '$.gone', type: 'jsonpath' }),
      check({ context: '$response.body', condition: "$.items[?@.id == 'i0']", type: { type: 'jsonpath', version: 'rfc9535' } }),
      // What is selected may well be null: the node is there.
      check({ context: '$response.body', condition: '$.data', type: 'jsonpath' }),
    ]

    // Assert
    expect(results.map((result) => result.met)).toEqual([true, false, true, true])
  })

  it('applies a JSONPath filter to the members of an object, as RFC 9535 defines it', () => {
    // Arrange: the filter tests each member's value (`'placed'`, `1`), none of which has a `status`, and nothing
    // differs from 'cancelled'. It never tests the order itself.
    const notCancelled = { context: '$response.body', condition: "$[?@.status != 'cancelled']", type: 'jsonpath' }
    const placed = { ...notCancelled, condition: "$[?@.status == 'placed']" }

    // Act
    const results = [
      check(notCancelled, { id: 1, status: 'placed' }),
      check(notCancelled, { id: 1, status: 'cancelled' }),
      check(notCancelled, {}),
      check(placed, { id: 1, status: 'placed' }),
      check(placed, [{ status: 'placed' }]),
      check(notCancelled, [{ status: 'cancelled' }]),
    ]

    // Assert
    expect(results.map((result) => result.met)).toEqual([true, true, false, false, true, false])
  })

  it('substitutes the expressions embedded in a regex or JSONPath condition', () => {
    // Arrange
    const regex = { context: '$inputs.username', condition: '^({$inputs.username})$', type: 'regex' }
    const jsonpath = { context: '$response.body', condition: '$.items[?(@.id == "{$inputs.wanted}")]', type: 'jsonpath' }
    const inputs = (wanted: string) => scopeWith({ inputs: { username: 'ada', wanted } })

    // Act
    const results = [checkCriterion(regex, inputs('i0')), checkCriterion(jsonpath, inputs('i0')), checkCriterion(jsonpath, inputs('i1'))]

    // Assert: the criterion is reported as it is written.
    expect(results).toEqual([
      { condition: regex.condition, met: true },
      { condition: jsonpath.condition, met: true },
      { condition: jsonpath.condition, met: false },
    ])
  })

  it('does not meet a condition whose embedded expression has no value', () => {
    // Act: with nothing in its place the pattern would match everything.
    const result = check({ context: '$response.body', condition: '{$inputs.gone}', type: 'regex' })

    // Assert
    expect(result.met).toBe(false)
    expect(result.error).toContain('$inputs.gone')
  })

  it.each(['$inputs.gone', '$inputs.nothing'])('fails when the context is %s, which has no value or is null', (context) => {
    // Act
    const results = [check({ context, condition: '.*', type: 'regex' }), check({ context, condition: '$', type: 'jsonpath' })]

    // Assert
    expect(results.map((result) => result.met)).toEqual([false, false])
  })

  it.each([
    ['an invalid regex', { context: '$statusCode', condition: '(', type: 'regex' }],
    ['an invalid JSONPath', { context: '$response.body', condition: '$[?', type: 'jsonpath' }],
    ['a missing context', { condition: '.*', type: 'regex' }],
    ['XPath over JSON', { context: '$response.body', condition: '/a', type: 'xpath' }],
    ['an unknown type', { context: '$response.body', condition: 'true', type: { type: 'cel', version: '1' } }],
  ])('never meets %s, and says why', (_, criterion) => {
    // Act
    const result = check(criterion)

    // Assert
    expect(result.met).toBe(false)
    expect(result.error).toBeTruthy()
  })
})

describe('numbers in a condition', () => {
  it.each(['1x == 1', '1.2.3 == 1', '1. == 1', '1e == 1', '1e+ == 1', '0x10 == 16', `${'9'.repeat(200_000)}x == 1`])('are read whole or not at all', (condition) => {
    // Act
    const result = checkCriterion({ condition }, scopeWith())

    // Assert
    expect(result.met).toBe(false)
    expect(result.error).toMatch(/^Cannot read the condition/)
  })

  it.each(['1e+2 == 100', '1.5E-1 == 0.15', '-2<-1', '(3)==3'])('may have a sign and an exponent: %s', (condition) => {
    // Assert
    expect(checkCriterion({ condition }, scopeWith())).toEqual({ condition, met: true })
  })
})

describe('a condition of any length', () => {
  it.each([
    ['spaces', `${' '.repeat(200_000)}x`],
    ['quotes', `'${"''".repeat(100_000)}x`],
    ['open brackets', `$${'['.repeat(200_000)}`],
    ['expressions', `${'$url '.repeat(40_000)}x`],
    ['brackets', `$${'[a]'.repeat(70_000)} x`],
  ])('is read or refused at once: %s', (_, condition) => {
    // Act
    const started = performance.now()
    const result = checkCriterion({ condition }, scopeWith())

    // Assert: a second is plenty, where quadratic time takes many.
    expect(result.met).toBe(false)
    expect(performance.now() - started).toBeLessThan(1000)
  })

  it("keeps what is quoted or in brackets together: it''s", () => {
    // Arrange
    const scope = scopeWith({ inputs: { text: "it's == (1)", list: [{ a: 1 }] } })

    // Assert
    expect(checkCriterion({ condition: "$inputs.text=='it''s == (1)'&&$inputs.list[0].a==1" }, scope).met).toBe(true)
  })
})
