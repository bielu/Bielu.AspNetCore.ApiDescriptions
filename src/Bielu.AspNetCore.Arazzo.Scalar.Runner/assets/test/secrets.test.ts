import { describe, expect, it } from 'vitest'
import { maskUrl, passwordsIn, type Secret } from '../src/secrets'

const password = { type: 'string', format: 'password' }

describe('passwordsIn', () => {
  it.each<[string, unknown, unknown, Secret[]]>([
    ['a property', { properties: { password, user: { type: 'string' } } }, { password: 'p', user: 'u' }, [['password', 'p']]],
    ['an object in an object', { properties: { credentials: { properties: { password } } } }, { credentials: { password: 'p' } }, [['password', 'p']]],
    ['a list', { properties: { codes: { type: 'array', items: password } } }, { codes: ['a', 'b'] }, [['codes', 'a'], ['codes', 'b']]],
    ['objects in a list', { properties: { users: { items: { properties: { pin: password } } } } }, { users: [{ pin: 'a' }, { pin: 'b' }] }, [['pin', 'a'], ['pin', 'b']]],
    ['the first items of a list', { properties: { pair: { prefixItems: [{ type: 'string' }, password] } } }, { pair: ['u', 'p'] }, [['pair', 'p']]],
    ['a map', { properties: { keys: { additionalProperties: password } } }, { keys: { one: 'a' } }, [['one', 'a']]],
    ['a reusable schema', { properties: { login: { $ref: '#/components/inputs/login' } } }, { login: { password: 'p' } }, [['password', 'p']]],
    ['a composed schema', { allOf: [{ properties: { password } }] }, { password: 'p' }, [['password', 'p']]],
    ['a schema that composes itself', { $ref: '#/components/inputs/circle' }, { password: 'p' }, [['password', 'p']]],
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
    ['a segment of the path', 'https://a.b/reset/s%26cr%C3%A9t%201%2F/now', 'https://a.b/reset/••••••/now'],
    ['a list in the path', 'https://a.b/x,s%26cr%C3%A9t%201%2F', 'https://a.b/x,••••••'],
    ['a credential, by its name', 'https://a.b/c?api_key=k&page=2', 'https://a.b/c?api_key=••••••&page=2'],
    ['nothing else', 'https://a.b/100%/c?empty=&page=2&bad={', 'https://a.b/100%/c?empty=&page=2&bad={'],
  ])('hides %s', (_, url, expected) => {
    // Act
    const masked = maskUrl(url, [['password', 's&crét 1/'], ['other', '']], ['api_key'])

    // Assert
    expect(masked).toBe(expected)
  })
})
