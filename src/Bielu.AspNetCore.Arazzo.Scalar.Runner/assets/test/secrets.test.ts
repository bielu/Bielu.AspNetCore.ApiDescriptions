import { describe, expect, it } from 'vitest'
import { HIDDEN, maskText, maskUrl, maskValue, passwordsIn } from '../src/secrets'

const password = { type: 'string', format: 'password' }

describe('passwordsIn', () => {
  it.each<[string, unknown, unknown, string[]]>([
    ['a property', { properties: { password, user: { type: 'string' } } }, { password: 'p', user: 'u' }, ['p']],
    ['an object in an object', { properties: { credentials: { properties: { password } } } }, { credentials: { password: 'p' } }, ['p']],
    ['a list', { properties: { codes: { type: 'array', items: password } } }, { codes: ['a', 'b'] }, ['a', 'b']],
    ['objects in a list', { properties: { users: { items: { properties: { pin: password } } } } }, { users: [{ pin: 'a' }, { pin: 'b' }] }, ['a', 'b']],
    ['the first items of a list', { properties: { pair: { prefixItems: [{ type: 'string' }, password] } } }, { pair: ['u', 'p'] }, ['p']],
    ['a map', { properties: { keys: { additionalProperties: password } } }, { keys: { one: 'a' } }, ['a']],
    ['a reusable schema', { properties: { login: { $ref: '#/components/inputs/login' } } }, { login: { password: 'p' } }, ['p']],
    ['a composed schema', { allOf: [{ properties: { password } }] }, { password: 'p' }, ['p']],
    ['a schema that composes itself', { $ref: '#/components/inputs/circle' }, { password: 'p' }, ['p']],
    ['inputs that are not what the schema says', { properties: { credentials: { properties: { password } }, password } }, { credentials: 'text', password: null }, []],
    ['no inputs', { properties: { password } }, null, []],
    ['no schema', undefined, { password: 'p' }, []],
  ])('finds the passwords of %s', (_, schema, inputs, expected) => {
    // Arrange
    const circle: Record<string, unknown> = { properties: { password }, anyOf: [{ $ref: '#/components/inputs/circle' }] }
    const document = { components: { inputs: { login: { properties: { password } }, circle } } }

    // Act
    const found = passwordsIn(document, schema, inputs)

    // Assert
    expect(found).toEqual(expected)
  })
})

describe('maskUrl', () => {
  it.each([
    ['a query parameter of any name', 'https://a.b/c?user=demo&pw=s%26cr%C3%A9t+1%2F', 'https://a.b/c?user=demo&pw=••••••'],
    ['one of a list', 'https://a.b/c?pw=x&pw=s%26cr%C3%A9t+1%2F', 'https://a.b/c?pw=x&pw=••••••'],
    ['an object written as JSON', `https://a.b/c?${new URLSearchParams({ login: '{"password":"s&crét 1/"}' })}`, 'https://a.b/c?login=••••••'],
    ['part of a query parameter', 'https://a.b/c?q=is%20s%26cr%C3%A9t%201%2F!', 'https://a.b/c?q=••••••'],
    ['a segment of the path', 'https://a.b/reset/s%26cr%C3%A9t%201%2F/now', 'https://a.b/reset/••••••/now'],
    ['a list in the path', 'https://a.b/x,s%26cr%C3%A9t%201%2F', 'https://a.b/x,••••••'],
    ['a credential, by its name', 'https://a.b/c?api_key=k&page=2', 'https://a.b/c?api_key=••••••&page=2'],
    ['nothing else', 'https://a.b/100%/c?empty=&page=2&bad={', 'https://a.b/100%/c?empty=&page=2&bad={'],
  ])('hides %s', (_, url, expected) => {
    // Act
    const masked = maskUrl(url, ['s&crét 1/', 'a.b', ''], ['api_key'])

    // Assert
    expect(masked).toBe(expected)
  })
})

describe('maskText', () => {
  it.each([
    ['part of a text', 'code=hunter22!', 'code=••••••!'],
    ['every time it is there', 'hunter22,hunter22', '••••••,••••••'],
    ['the longest of two', 'hunter22-long', '••••••'],
    ['written as JSON', String.raw`{"code":"a\"b\\c"}`, '{"code":"••••••"}'],
    ['encoded for a URL', 'at /reset/a%22b%5Cc', 'at /reset/••••••'],
    ['a short one that stands by itself', 'cvc 7+1.', 'cvc ••••••.'],
    ['but no short one inside a word or number', '17+12', '17+12'],
  ])('hides a password: %s', (_, text, expected) => {
    // Act
    const masked = maskText(text, ['hunter22', '', 'hunter22-long', 'a"b\\c', '7+1'])

    // Assert
    expect(masked).toBe(expected)
  })
})

describe('maskText in XML', () => {
  const secret = `a&b<c>"d'\te`

  it.each([
    ['as text', `<pin>a&amp;b&lt;c&gt;"d'\te</pin>`, '<pin>••••••</pin>'],
    ['as an attribute', '<x pin="a&amp;b&lt;c>&quot;d&apos;&#9;e"/>', '<x pin="••••••"/>'],
    ['with numbers for the characters', '<pin>a&#38;b&#x3C;c&#x3e;&#034;d&#39;&#x09;e</pin>', '<pin>••••••</pin>'],
    ['as it is, in CDATA', `<![CDATA[${secret}]]>`, '<![CDATA[••••••]]>'],
    ['and nothing else', '<pin>a&amp;b&lt;c</pin>', '<pin>a&amp;b&lt;c</pin>'],
  ])('hides a password %s', (_, text, expected) => {
    // Act + Assert
    expect(maskText(text, [secret])).toBe(expected)
  })

  it('hides a whole escape at the end of a password, and a short password only by itself', () => {
    // Act + Assert
    expect(maskText('<pin>hunter&amp;</pin>', ['hunter&'])).toBe('<pin>••••••</pin>')
    expect(maskText('<a>x&amp;y</a><b>&amp;</b>', ['&'])).toBe('<a>x&amp;y</a><b>••••••</b>')
  })
})

describe('maskValue', () => {
  it('hides the cookies of a request', () => {
    // Act + Assert
    expect(maskValue({ Cookie: 'session=s3; theme=dark', Accept: '*/*' }, [])).toEqual({ Cookie: HIDDEN, Accept: '*/*' })
  })

  it('hides passwords under any name and at any depth, and the credentials of an Authorization header', () => {
    // Arrange
    const value = { code: '1234', list: ['PIN 1234', 1234, 12345, true, null], headers: { Authorization: 'Bearer t0k3n', accept: '*/*' } }

    // Act
    const masked = maskValue(value, ['1234'])

    // Assert
    expect(masked).toEqual({ code: '••••••', list: ['PIN ••••••', '••••••', 12345, true, null], headers: { Authorization: 'Bearer ••••••', accept: '*/*' } })
  })
})
