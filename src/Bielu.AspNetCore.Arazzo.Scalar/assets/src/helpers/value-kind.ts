import type { ArazzoDocument, ArazzoStep, ArazzoWorkflow } from '../types'
import { INPUTS_NODE_ID } from './data-flow'
import { asSelector } from './format'
import { deref, resolveStepTarget } from './resolve-target'

type AnyRecord = Record<string, any>

const isRecord = (value: unknown): value is AnyRecord => !!value && typeof value === 'object' && !Array.isArray(value)

/**
 * Where on a call or message a value passed in a workflow comes from, as the Data flow arrows tag it: a
 * response's `body` or `header`, the `HTTP` exchange itself (`$statusCode`, `$url`, `$method`, `$request.*`), a
 * message's `payload` or header (`message-header`, tagged with the protocol of the message's channel), or an `input`.
 */
export type ValueKindName = 'input' | 'body' | 'header' | 'http' | 'payload' | 'message-header'

/** The kinds in the order the legend lists them. */
export const VALUE_KIND_ORDER: readonly ValueKindName[] = ['input', 'body', 'header', 'http', 'payload', 'message-header']

export type ValueKind = {
  kind: ValueKindName
  /** The short tag shown after the value on its arrow: `body`, `header`, `HTTP`, `payload`, `kafka header`, `input`. */
  tag: string
  /** The kind in words, for the flow details: "HTTP response header etag", "Kafka message header traceId". */
  description: string
  /** The value's schema when the kind alone gives it: a status code is an integer, a URL or method a string. */
  schema?: AnyRecord
}

/** How the flow details name a protocol an AsyncAPI server gives in lower case. */
const PROTOCOL_NAMES = new Map<string, string>(Object.entries({
  amqp: 'AMQP',
  amqps: 'AMQP',
  http: 'HTTP',
  https: 'HTTP',
  ibmmq: 'IBM MQ',
  jms: 'JMS',
  kafka: 'Kafka',
  'kafka-secure': 'Kafka',
  mqtt: 'MQTT',
  'secure-mqtt': 'MQTT',
  mercure: 'Mercure',
  nats: 'NATS',
  pulsar: 'Pulsar',
  redis: 'Redis',
  sns: 'SNS',
  solace: 'Solace',
  sqs: 'SQS',
  stomp: 'STOMP',
  ws: 'WebSocket',
  wss: 'WebSocket',
  googlepubsub: 'Google Pub/Sub',
}))

/** The tag a protocol gives a message header: secure variants are tagged as the protocol (`kafka-secure` → `kafka`). */
const PROTOCOL_TAGS = new Map<string, string>(Object.entries({ amqps: 'amqp', https: 'http', 'kafka-secure': 'kafka', 'secure-mqtt': 'mqtt', wss: 'ws' }))
const protocolTag = (protocol: string): string => PROTOCOL_TAGS.get(protocol) ?? protocol

/**
 * The protocol a message on the step's channel travels over: that of the servers the channel lists (AsyncAPI 3
 * `$ref`s, AsyncAPI 2 names), else that of every server of the document, when they agree on one.
 */
const channelProtocol = (document: ArazzoDocument, step: ArazzoStep, documents: Record<string, unknown>): string | undefined => {
  const target = resolveStepTarget(document, step, documents)
  if (target?.kind !== 'channel' || !target.documentName) {
    return undefined
  }
  const root = documents[target.documentName]
  if (!isRecord(root)) {
    return undefined
  }
  const servers = isRecord(root.servers) ? root.servers : {}
  const listed = Array.isArray(target.channel?.servers) ? (target.channel.servers as unknown[]) : undefined
  const candidates = listed?.length
    ? listed.map((entry) => (typeof entry === 'string' ? servers[entry] : deref(root, entry)))
    : Object.values(servers).map((server) => deref(root, server))
  const protocols = new Set(
    candidates.flatMap((server) => (isRecord(server) && typeof server.protocol === 'string' && server.protocol ? [server.protocol.toLowerCase()] : [])),
  )
  return protocols.size === 1 ? [...protocols][0] : undefined
}

/** What an output's expression (a Selector Object's context) reads, without the JSON Pointer into it. */
const outputBase = (value: unknown): string | undefined => {
  if (typeof value === 'string') {
    return value.trim().split('#')[0]
  }
  return asSelector(value)?.context.trim().split('#')[0]
}

/**
 * Whether an output selects part of what its expression reads: a JSON Pointer after it (`$statusCode#/x`), or a
 * Selector Object's selector other than the whole value (`''`, `$`).
 */
const narrows = (value: unknown): boolean => {
  if (typeof value === 'string') {
    const hash = value.indexOf('#')
    return hash >= 0 && value.slice(hash + 1).trim() !== ''
  }
  const selector = asSelector(value)
  return !!selector && (narrows(selector.context) || !['', '$'].includes(selector.selector.trim()))
}

/** The HTTP exchange values a step's output can be set from. */
const HTTP_VALUES = new Map<string, { description: string; schema: AnyRecord }>([
  ['$statusCode', { description: "HTTP call value: the response's status code", schema: { type: 'integer' } }],
  ['$url', { description: 'HTTP call value: the URL of the request', schema: { type: 'string', format: 'uri' } }],
  ['$method', { description: 'HTTP call value: the method of the request', schema: { type: 'string' } }],
])

/** The kind of what an expression reads, following an output passed on from another step or an input. */
const expressionKind = (
  document: ArazzoDocument,
  workflow: ArazzoWorkflow,
  step: ArazzoStep | undefined,
  base: string,
  documents: Record<string, unknown>,
  seen: ReadonlySet<string>,
): ValueKind | undefined => {
  if (base === '$response.body') {
    return { kind: 'body', tag: 'body', description: 'HTTP response body' }
  }
  if (base.startsWith('$response.header.')) {
    return { kind: 'header', tag: 'header', description: `HTTP response header ${base.slice('$response.header.'.length)}` }
  }
  const http = HTTP_VALUES.get(base)
  if (http) {
    return { kind: 'http', tag: 'HTTP', ...http }
  }
  if (base.startsWith('$request.')) {
    return { kind: 'http', tag: 'HTTP', description: `HTTP call value: the request's ${base.slice('$request.'.length).replace('.', ' ')}` }
  }
  if (base === '$message.payload') {
    return { kind: 'payload', tag: 'payload', description: 'message payload' }
  }
  if (base.startsWith('$message.header.')) {
    const name = base.slice('$message.header.'.length)
    const protocol = step ? channelProtocol(document, step, documents) : undefined
    return protocol
      ? {
          kind: 'message-header',
          tag: `${protocolTag(protocol)} header`,
          description: `${PROTOCOL_NAMES.get(protocol) ?? protocol} message header ${name}`,
        }
      : { kind: 'message-header', tag: 'message header', description: `message header ${name}` }
  }
  if (base.startsWith('$inputs.')) {
    return { kind: 'input', tag: 'input', description: "the workflow's input" }
  }
  const forwarded = /^\$steps\.([^.]+)\.outputs\.(.+)$/.exec(base)
  if (forwarded) {
    return valueKind(document, workflow, forwarded[1]!, forwarded[2]!, documents, seen)
  }
  return undefined
}

/**
 * The kind of a value a Data flow node produces: an input of the workflow, or a step's output, by the expression
 * the step sets it from. `undefined` for another workflow's output, a literal or anything else this cannot tell.
 * An output passed on from another step is followed back to where it is made, `seen` stopping a cycle; one that
 * selects part of its value keeps the kind but not the kind's schema.
 */
export const valueKind = (
  document: ArazzoDocument,
  workflow: ArazzoWorkflow,
  producer: string,
  name: string,
  documents: Record<string, unknown>,
  seen: ReadonlySet<string> = new Set(),
): ValueKind | undefined => {
  if (producer === INPUTS_NODE_ID) {
    return { kind: 'input', tag: 'input', description: "the workflow's input" }
  }
  const key = `${producer}\u0000${name}`
  if (seen.has(key)) {
    return undefined
  }
  const step = workflow.steps?.find((candidate) => candidate.stepId === producer)
  const output = step?.outputs && Object.prototype.hasOwnProperty.call(step.outputs, name) ? step.outputs[name] : undefined
  const base = outputBase(output)
  const kind = base ? expressionKind(document, workflow, step, base, documents, new Set([...seen, key])) : undefined
  if (!kind || !kind.schema || !narrows(output)) {
    return kind
  }
  const { schema: _schema, ...rest } = kind
  return rest
}
