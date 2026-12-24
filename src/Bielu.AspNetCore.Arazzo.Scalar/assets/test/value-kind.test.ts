// @vitest-environment happy-dom
import { describe, expect, it } from 'vitest'
import { buildDataFlowGraph, INPUTS_NODE_ID, OUTPUTS_NODE_ID } from '../src/helpers/data-flow'
import { describeFlow } from '../src/helpers/data-flow-values'
import { valueKind } from '../src/helpers/value-kind'
import { layoutWorkflowGraph, truncateLabelParts } from '../src/helpers/workflow-graph'
import type { ArazzoDocument, ArazzoWorkflow as Workflow } from '../src/types'

/** An AsyncAPI document whose channels are served over Kafka, SQS, or either. */
const events = {
  asyncapi: '3.0.0',
  'x-scalar-original-source-url': '/asyncapi.json',
  servers: { broker: { protocol: 'kafka' }, queue: { protocol: 'sqs' } },
  channels: {
    bankUpdated: { address: 'bank-updated', servers: [{ $ref: '#/servers/broker' }] },
    bankAudit: { address: 'bank-audit', servers: [{ $ref: '#/servers/queue' }] },
    anywhere: { address: 'anywhere' },
  },
}

const bank: Workflow = {
  workflowId: 'bank',
  inputs: { type: 'object', properties: { page: { type: 'integer' } } },
  steps: [
    {
      stepId: 'get',
      operationId: 'getBank',
      parameters: [{ name: 'page', in: 'query', value: '$inputs.page' }],
      outputs: { bank: '$response.body', etag: '$response.header.etag', status: '$statusCode', url: '$url', sent: '$request.body', page: '$inputs.page' },
    },
    {
      stepId: 'publish',
      channelPath: '{$sourceDescriptions.events.url}#/channels/bankUpdated',
      action: 'send',
      outputs: { eventId: '$message.payload#/id', partition: '$message.header.partition', again: '$steps.get.outputs.etag' },
    },
    { stepId: 'audit', channelPath: '{$sourceDescriptions.events.url}#/channels/bankAudit', action: 'receive', outputs: { traceId: '$message.header.traceId' } },
    { stepId: 'listen', channelPath: '{$sourceDescriptions.events.url}#/channels/anywhere', action: 'receive', outputs: { key: '$message.header.key' } },
    {
      stepId: 'after',
      operationId: 'x',
      parameters: [{ name: 'id', in: 'path', value: '$steps.get.outputs.bank#/id' }],
      outputs: { fixed: 'literal', other: '$workflows.other.outputs.x' },
    },
  ],
  outputs: {
    status: '$steps.get.outputs.status',
    etag: '$steps.get.outputs.etag',
    partition: '$steps.publish.outputs.partition',
    traceId: '$steps.audit.outputs.traceId',
  },
}

const document: ArazzoDocument = {
  arazzo: '1.1.0',
  sourceDescriptions: [{ name: 'events', url: '/asyncapi.json', type: 'asyncapi' }],
  workflows: [bank],
}

const documents = { events }

describe('valueKind', () => {
  it('tells a response body and header, an HTTP call value and a request value apart', () => {
    // Act
    const kinds = ['bank', 'etag', 'status', 'url', 'sent'].map((name) => valueKind(document, bank, 'get', name, documents))

    // Assert
    expect(kinds.map((kind) => [kind?.kind, kind?.tag])).toEqual([
      ['body', 'body'],
      ['header', 'header'],
      ['http', 'HTTP'],
      ['http', 'HTTP'],
      ['http', 'HTTP'],
    ])
    expect(kinds[1]!.description).toBe('HTTP response header etag')
    expect(kinds[2]).toMatchObject({ description: "HTTP call value: the response's status code", schema: { type: 'integer' } })
    expect(kinds[4]!.description).toBe("HTTP call value: the request's body")
  })

  it("tags a message header with the protocol of its channel's servers, else as a message header", () => {
    // Act
    const partition = valueKind(document, bank, 'publish', 'partition', documents)
    const traceId = valueKind(document, bank, 'audit', 'traceId', documents)
    // The channel lists no servers, and the document's servers disagree on the protocol.
    const key = valueKind(document, bank, 'listen', 'key', documents)
    const unloaded = valueKind(document, bank, 'publish', 'partition', {})

    // Assert
    expect(partition).toEqual({ kind: 'message-header', tag: 'kafka header', description: 'Kafka message header partition' })
    expect(traceId).toMatchObject({ tag: 'sqs header', description: 'SQS message header traceId' })
    expect(key).toEqual({ kind: 'message-header', tag: 'message header', description: 'message header key' })
    expect(unloaded!.tag).toBe('message header')
  })

  it("reads an AsyncAPI 2 channel's server names, and the document's servers when they agree on one protocol", () => {
    // Arrange
    const v2 = { ...events, asyncapi: '2.6.0', channels: { bankUpdated: { servers: ['queue'] }, anywhere: {} } }
    const single = { ...events, servers: { broker: { protocol: 'kafka-secure' } } }

    // Act
    const named = valueKind(document, bank, 'publish', 'partition', { events: v2 })
    const shared = valueKind(document, bank, 'listen', 'key', { events: single })

    // Assert
    expect(named!.tag).toBe('sqs header')
    expect(shared).toMatchObject({ tag: 'kafka header', description: 'Kafka message header key' })
  })

  it('names a payload and an input, follows a forwarded output, and leaves anything else untagged', () => {
    // Act
    const eventId = valueKind(document, bank, 'publish', 'eventId', documents)
    const input = valueKind(document, bank, INPUTS_NODE_ID, 'page', documents)
    const forwardedInput = valueKind(document, bank, 'get', 'page', documents)
    const forwardedHeader = valueKind(document, bank, 'publish', 'again', documents)

    // Assert
    expect(eventId).toEqual({ kind: 'payload', tag: 'payload', description: 'message payload' })
    expect(input!.tag).toBe('input')
    expect(forwardedInput!.tag).toBe('input')
    expect(forwardedHeader!.tag).toBe('header')
    expect(valueKind(document, bank, 'after', 'fixed', documents)).toBeUndefined()
    expect(valueKind(document, bank, 'after', 'other', documents)).toBeUndefined()
    expect(valueKind(document, bank, 'missing', 'x', documents)).toBeUndefined()
  })

  it('follows a forwarded output however long the chain, and stops at a cycle', () => {
    // Arrange: s5.x forwards s4.x, … back to s0.x, which reads the body; a.x and b.x forward each other.
    const steps = [
      { stepId: 's0', operationId: 'x', outputs: { x: '$response.body' } },
      ...[1, 2, 3, 4, 5].map((n) => ({ stepId: `s${n}`, operationId: 'x', outputs: { x: `$steps.s${n - 1}.outputs.x` } })),
      { stepId: 'a', operationId: 'x', outputs: { x: '$steps.b.outputs.x' } },
      { stepId: 'b', operationId: 'x', outputs: { x: '$steps.a.outputs.x' } },
    ]
    const chain: Workflow = { workflowId: 'chain', steps }

    // Act
    const far = valueKind(document, chain, 's5', 'x', documents)
    const cycle = valueKind(document, chain, 'a', 'x', documents)

    // Assert
    expect(far!.tag).toBe('body')
    expect(cycle).toBeUndefined()
  })

  it('keeps the kind of a value that selects part of an HTTP call value, but not its schema', () => {
    // Arrange
    const narrowed: Workflow = {
      workflowId: 'narrowed',
      steps: [
        {
          stepId: 'a',
          operationId: 'x',
          outputs: {
            whole: '$statusCode',
            root: { context: '$statusCode', selector: '$', type: 'jsonpath' },
            part: { context: '$statusCode', selector: '$.x', type: 'jsonpath' },
            pointer: '$statusCode#/x',
          },
        },
        { stepId: 'b', operationId: 'x', outputs: { whole: '$steps.a.outputs.whole', part: '$steps.a.outputs.part' } },
      ],
    }
    const kindOf = (producer: string, name: string) => valueKind(document, narrowed, producer, name, documents)

    // Act
    const schemas = [['a', 'whole'], ['a', 'root'], ['a', 'part'], ['a', 'pointer'], ['b', 'whole'], ['b', 'part']].map(([producer, name]) =>
      kindOf(producer!, name!),
    )

    // Assert
    expect(schemas.map((kind) => kind?.tag)).toEqual(['HTTP', 'HTTP', 'HTTP', 'HTTP', 'HTTP', 'HTTP'])
    expect(schemas.map((kind) => kind?.schema?.type)).toEqual(['integer', 'integer', undefined, undefined, 'integer', undefined])
  })

  it("reads only a step's own outputs and the protocols it knows, not inherited object keys", () => {
    // Arrange
    const inherited: Workflow = {
      workflowId: 'inherited',
      steps: [
        { stepId: 'a', operationId: 'x', outputs: { x: 'constructor' } },
        { stepId: 'b', operationId: 'x', outputs: { y: '$steps.a.outputs.x' } },
        { stepId: 'c', channelPath: '{$sourceDescriptions.events.url}#/channels/anywhere', action: 'receive', outputs: { key: '$message.header.key' } },
      ],
    }
    const odd = { ...events, servers: { broker: { protocol: 'constructor' } } }

    // Act
    const literal = valueKind(document, inherited, 'b', 'y', documents)
    const missing = valueKind(document, inherited, 'a', 'toString', documents)
    const header = valueKind(document, inherited, 'c', 'key', { events: odd })

    // Assert
    expect(literal).toBeUndefined()
    expect(missing).toBeUndefined()
    expect(header).toEqual({ kind: 'message-header', tag: 'constructor header', description: 'constructor message header key' })
  })
})

describe('the Data flow tags', () => {
  const kindOf = (producer: string, name: string) => valueKind(document, bank, producer, name, documents)

  it("follows each value on an arrow with its kind's tag, as pieces that join into the label", () => {
    // Act
    const graph = buildDataFlowGraph(document, bank, undefined, kindOf)
    const toOutputs = graph.edges.find((edge) => edge.from === 'get' && edge.to === OUTPUTS_NODE_ID)!
    const toAfter = graph.edges.find((edge) => edge.from === 'get' && edge.to === 'after')!

    // Assert
    expect(toOutputs.label).toBe('etag header, status HTTP')
    expect(toOutputs.labelParts).toEqual([
      { text: 'etag' },
      { text: ' header', kind: 'header' },
      { text: ', ' },
      { text: 'status' },
      { text: ' HTTP', kind: 'http' },
    ])
    expect(toAfter.label).toBe('bank#/id body')
    expect(graph.edges.find((edge) => edge.from === 'audit')!.label).toBe('traceId sqs header')
  })

  it('leaves an arrow without tags when no value has a kind, and labels without kindOf as before', () => {
    // Arrange
    const plain: Workflow = { workflowId: 'plain', steps: [{ stepId: 'a', outputs: { x: 'literal' } }, { stepId: 'b', parameters: [{ name: 'x', value: '$steps.a.outputs.x' }] }] }

    // Act
    const [untagged] = buildDataFlowGraph(document, plain, undefined, (producer, name) => valueKind(document, plain, producer, name, documents)).edges
    const without = buildDataFlowGraph(document, bank).edges.find((edge) => edge.from === 'get' && edge.to === OUTPUTS_NODE_ID)!

    // Assert
    expect(untagged).toMatchObject({ label: 'x' })
    expect(untagged!.labelParts).toBeUndefined()
    expect(without.label).toBe('etag, status')
    expect(without.labelParts).toBeUndefined()
  })

  it('cuts the pieces with the label, keeping their kinds, and ends them with the ellipsis', () => {
    // Arrange
    const parts = [{ text: 'orderId' }, { text: ' body', kind: 'body' as const }, { text: ', ' }, { text: 'etag' }, { text: ' header', kind: 'header' as const }]

    // Act
    const cut = truncateLabelParts(parts, 'orderId bo…')
    const whole = truncateLabelParts(parts, 'orderId body, etag header')

    // Assert
    expect(cut).toEqual([{ text: 'orderId' }, { text: ' bo', kind: 'body' }, { text: '…' }])
    expect(whole).toEqual(parts)
  })

  it('carries the pieces into the layout, cut as its label is', () => {
    // Arrange: enough values that the label is cut.
    const many: Workflow = {
      workflowId: 'many',
      steps: [
        { stepId: 'a', outputs: Object.fromEntries(Array.from({ length: 6 }, (_, index) => [`value${index}`, '$response.body'])) },
        { stepId: 'b', parameters: Array.from({ length: 6 }, (_, index) => ({ name: `p${index}`, value: `$steps.a.outputs.value${index}` })) },
      ],
    }

    // Act
    const [edge] = layoutWorkflowGraph(buildDataFlowGraph(document, many, undefined, (producer, name) => valueKind(document, many, producer, name, documents))).edges

    // Assert
    expect(edge!.fullLabel).toContain('value5 body')
    expect(edge!.labelParts!.map((part) => part.text).join('')).toBe(edge!.label)
    expect(edge!.labelParts!.at(-1)).toEqual({ text: '…' })
  })
})

describe('the flow details of a value by its kind', () => {
  it('says what kind of value each is, and gives an HTTP call value the schema its kind has', () => {
    // Act
    const [etag, status] = describeFlow(document, bank, 'get', OUTPUTS_NODE_ID, ['etag', 'status'], documents)
    const [traceId] = describeFlow(document, bank, 'audit', OUTPUTS_NODE_ID, ['traceId'], documents)

    // Assert
    expect(etag).toMatchObject({ kind: 'HTTP response header etag' })
    expect(etag!.schema).toBeUndefined()
    expect(status).toMatchObject({ kind: "HTTP call value: the response's status code", schema: { name: 'status', type: 'integer' } })
    expect(traceId).toMatchObject({ kind: 'SQS message header traceId' })
  })
})
