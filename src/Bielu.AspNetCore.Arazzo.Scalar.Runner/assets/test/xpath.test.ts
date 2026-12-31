// @vitest-environment happy-dom
import { describe, expect, it, vi } from 'vitest'
import { runWorkflow, type StepRun } from '../src/engine'
import { checkCriterion, fillIn, type RunScope } from '../src/evaluate'
import type { HttpTransport } from '../src/transports'
import { replaceXPath, selectXPath } from '../src/xpath'

const pets = '<?xml version="1.0" encoding="utf-8"?>\n<root total="2"><pets><pet id="1">Rex</pet><pet id="2">Tom &amp; Co</pet></pets><none/></root>'
const soap = '<s:Envelope xmlns:s="urn:soap"><s:Body><order xmlns="urn:shop"><id>7</id></order></s:Body></s:Envelope>'

const scopeWith = (body: unknown): RunScope => ({ document: { arazzo: '1.1.0' }, inputs: { id: '2' }, outputs: {}, steps: {}, workflows: {}, exchange: { response: { body } } })
const check = (condition: string, body: unknown = pets, type: unknown = 'xpath') => checkCriterion({ context: '$response.body', condition, type } as never, scopeWith(body))

describe('an XPath criterion', () => {
  it.each([
    ['count(/root/pets/*) > 0', true],
    ['count(/root/pets/*) > 2', false],
    ['/root/pets', true],
    ['/root/cats', false],
    ['string(/root/none)', false],
    ['string(/root/pets/pet[1])', true],
    ['count(//cat)', false],
    ['/root/@total = 2', true],
    ["//pet[@id = '{$inputs.id}'] = 'Tom & Co'", true],
    ['every $pet in //pet satisfies $pet/@id castable as xs:integer', true],
    ["fn:contains(//pet[1], 'Re')", true],
  ])('%s: %s', (condition, expected) => {
    // Act + Assert
    expect(check(condition)).toEqual({ condition, met: expected })
  })

  it.each([
    ['a prefix the XML declares', '/s:Envelope/s:Body', true],
    ['any namespace', '//*:order/*:id = 7', true],
    ['none, which a name without a prefix means', '//order', false],
  ])('reads names in %s', (_, condition, expected) => {
    // Act + Assert
    expect(check(condition, soap)).toEqual({ condition, met: expected })
  })

  it.each([
    ['', '<root><parsererror>none</parsererror><ok>yes</ok></root>'],
    [' in the namespace browsers use for theirs', '<root xmlns="http://www.w3.org/1999/xhtml"><parsererror>none</parsererror><ok>yes</ok></root>'],
  ])('reads XML with a `parsererror` of its own%s', (_, body) => {
    // Act + Assert
    expect(check("//*:ok = 'yes'", body)).toEqual({ condition: "//*:ok = 'yes'", met: true })
  })

  it('takes an older version it names', () => {
    // Act + Assert
    expect(check('/root/pets', pets, { type: 'xpath', version: 'xpath-10' }).met).toBe(true)
  })

  it.each([
    ['the expression is invalid', '///', pets],
    ['a prefix is unknown', '/x:root', pets],
    ['the XML is broken', '/root', '<root><a></root>'],
    ['it is JSON', '/root', { root: 1 }],
    ['it is empty', 'true()', ''],
  ])('is not met when %s, and says why', (_, condition, body) => {
    // Act
    const result = check(condition, body)

    // Assert
    expect(result.met).toBe(false)
    expect(result.error).toBeTruthy()
  })

  it('is not met without a value, quietly', () => {
    // Act + Assert
    expect(check('true()', null)).toEqual({ condition: 'true()', met: false })
  })
})

describe('an XPath selector', () => {
  it.each([
    ['/root/@total', '2'],
    ['//pet[@id = 2]', 'Tom & Co'],
    ['//pet/text()', ['Rex', 'Tom & Co']],
    ['count(//pet)', 2],
    ['//pet/@id', ['1', '2']],
    ['/root/none', ''],
    ['//cat', undefined],
  ])('gives the value of %s', (selector, expected) => {
    // Act + Assert
    expect(selectXPath(selector, pets)).toEqual(expected)
  })

  it('gives an element that holds others as XML', () => {
    // Act + Assert
    expect(String(selectXPath('/root/pets', '<root><pets><pet>Rex</pet></pets></root>'))).toBe('<pets><pet>Rex</pet></pets>')
  })

  it('can stand wherever a value can, and has none when its context has none', () => {
    // Arrange
    const selector = { context: '$response.body', selector: '//pet[1]', type: { type: 'xpath', version: 'xpath-30' } }
    const missing: string[] = []

    // Act
    const results = [fillIn({ name: selector }, scopeWith(pets)), fillIn({ name: selector }, scopeWith(undefined), missing)]

    // Assert
    expect(results).toEqual([{ name: 'Rex' }, { name: undefined }])
    expect(missing).toContain('$response.body //pet[1]')
  })
})

describe('an XPath replacement', () => {
  it('sets the text of elements and attributes, and keeps the rest', () => {
    // Act
    const element = replaceXPath('//pet[@id = 1]', pets, '<Max>')!
    const attribute = replaceXPath('//pet/@id', element, '9')!

    // Assert
    expect(attribute).toBe('<?xml version="1.0" encoding="utf-8"?>\n<root total="2"><pets><pet id="9">&lt;Max&gt;</pet><pet id="9">Tom &amp; Co</pet></pets><none/></root>')
    expect(replaceXPath('//cat', pets, 'x')).toBeUndefined()
  })

  it.each(['/', '/ | /root/@total'])('of the whole document (%s) is refused, as it would change nothing', (expression) => {
    // Act + Assert
    expect(() => replaceXPath(expression, pets, 'x')).toThrow(`The replacement ${expression} selects the whole document`)
  })

  it.each([
    ['the only one its operation takes', { requestBody: { content: { 'application/xml': {} } } }, []],
    ['the one a header of the step gives', { requestBody: { content: { 'application/json': {} } } }, [{ name: 'content-type', in: 'header', value: 'text/xml' }]],
  ])('is what a replacement is when the content type is %s', async (_, operation, parameters) => {
    // Arrange
    const http = vi.fn<HttpTransport>(async () => ({ statusCode: 200 }))
    const step = { stepId: 'send', operationId: 'send', parameters, requestBody: { payload: '<order><id>7</id></order>', replacements: [{ target: '/order/id', value: '$inputs.id' }] } }
    const document = { arazzo: '1.1.0', sourceDescriptions: [{ name: 'api', url: 'https://docs.test/api.json', type: 'openapi' }], workflows: [{ workflowId: 'main', steps: [step] }] }
    const documents = { api: { openapi: '3.1.0', 'x-scalar-original-source-url': 'https://docs.test/api.json', paths: { '/send': { post: { operationId: 'send', ...operation } } } } }

    // Act
    const result = await runWorkflow({ document, documents, workflowId: 'main', inputs: { id: 42 }, http, channels: {} as never, steps: [], signal: new AbortController().signal })

    // Assert
    expect(result.error).toBeUndefined()
    expect(http.mock.calls[0]![0].body).toBe('<order><id>42</id></order>')
  })

  it('is what a replacement in an XML payload is, unless it says otherwise', async () => {
    // Arrange
    const http = vi.fn<HttpTransport>(async () => ({ statusCode: 200 }))
    const send = (target: string) => {
      const steps: StepRun[] = []
      const step = { stepId: 'send', operationId: 'send', requestBody: { contentType: 'application/soap+xml', payload: soap, replacements: [{ target, value: '$inputs.id' }] } }
      const document = { arazzo: '1.1.0', sourceDescriptions: [{ name: 'api', url: 'https://docs.test/api.json', type: 'openapi' }], workflows: [{ workflowId: 'main', steps: [step] }] }
      const documents = { api: { openapi: '3.1.0', 'x-scalar-original-source-url': 'https://docs.test/api.json', paths: { '/send': { post: { operationId: 'send' } } } } }
      return runWorkflow({ document, documents, workflowId: 'main', inputs: { id: 42 }, http, channels: {} as never, steps, signal: new AbortController().signal })
    }

    // Act
    const results = [await send('//*:id'), await send('//*:gone')]

    // Assert
    expect(http).toHaveBeenCalledOnce()
    expect(http.mock.calls[0]![0].body).toBe(soap.replace('>7<', '>42<'))
    expect(results.map((result) => result.error)).toEqual([undefined, 'Step send failed: The replacement //*:gone matches nothing in the payload'])
  })
})
