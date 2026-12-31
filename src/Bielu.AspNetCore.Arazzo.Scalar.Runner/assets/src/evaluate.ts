import { jsonpath } from 'json-p3'
import { expressionsIn, splitExpressions } from '@bielu/scalar-arazzo/helpers/expressions'
import { asSelector } from '@bielu/scalar-arazzo/helpers/format'
import { parseJsonPointer } from '@bielu/scalar-arazzo/helpers/resolve-target'
import type { ArazzoCriterion, ArazzoDocument } from '@bielu/scalar-arazzo/types'
import { matchesXPath, selectXPath } from './xpath'

/**
 * Evaluates Runtime Expressions (Arazzo §4.8), Selector Objects and criteria against a run's values. The view's
 * `helpers/expressions.ts` only says where an expression points on the page; this reads what it is worth.
 */

/** The request, response or message of the step being evaluated. */
export type Exchange = {
  url?: string
  method?: string
  statusCode?: number
  request?: { header?: Record<string, string>; query?: Record<string, unknown>; path?: Record<string, unknown>; body?: unknown }
  response?: { header?: Record<string, string>; body?: unknown }
  message?: { header?: Record<string, string>; payload?: unknown }
  /** How the call was authorized: the schemes used or missing, and the headers and query parameters to keep secret. */
  auth?: { schemes: string[]; missing?: string[]; secrets: string[] }
}

export type RunScope = {
  document: ArazzoDocument
  inputs: Record<string, unknown>
  outputs: Record<string, unknown>
  steps: Record<string, { outputs: Record<string, unknown> }>
  workflows: Record<string, { inputs: Record<string, unknown>; outputs: Record<string, unknown> }>
  exchange?: Exchange
}

/** A property an object has itself: the ones every object inherits (`constructor`) are no values of a run. */
export const own = (value: unknown, key: string | number): unknown =>
  value !== null && typeof value === 'object' && Object.prototype.hasOwnProperty.call(value, key) ? (value as Record<string, unknown>)[key] : undefined

/** Follows a JSON Pointer (RFC 6901): a list has its items only, and what does not start with `/` points nowhere. */
const pointer = (value: unknown, path: string): unknown => {
  if (path === '') {
    return value
  }
  return path.startsWith('/')
    ? parseJsonPointer(path).reduce((node, key) => (Array.isArray(node) && !/^\d+$/.test(key) ? undefined : own(node, key)), value)
    : undefined
}

/**
 * `name`, or a path into the value (`order.lines[0].sku`), which conditions may use. A name may hold dots itself,
 * so at every level the longest name there is wins.
 */
const read = (value: unknown, path: string): unknown => {
  if (path === '') {
    return value
  }
  const direct = own(value, path)
  if (direct !== undefined) {
    return direct
  }
  const index = /^\[([^\]]*)\]\.?/.exec(path)
  if (index) {
    return read(own(value, index[1]!), path.slice(index[0].length))
  }
  for (let end = path.length - 1; end > 0; end--) {
    if (path[end] === '.' || path[end] === '[') {
      const next = own(value, path.slice(0, end))
      const result = next === undefined ? undefined : read(next, path.slice(path[end] === '.' ? end + 1 : end))
      if (result !== undefined) {
        return result
      }
    }
  }
  return undefined
}

const header = (headers: Record<string, string> | undefined, name: string): string | undefined =>
  Object.entries(headers ?? {}).find(([key]) => key.toLowerCase() === name.toLowerCase())?.[1]

/** The value of one Runtime Expression, `undefined` when it has none. */
export const evaluateExpression = (expression: string, scope: RunScope): unknown => {
  const hash = expression.indexOf('#')
  const [head, first = '', ...others] = (hash < 0 ? expression : expression.slice(0, hash)).split('.')
  const rest = others.join('.')
  const at = (value: unknown) => (hash < 0 ? value : pointer(value, expression.slice(hash + 1)))
  // By the parts, not by `rest`: a name may end in `.`, which leaves an empty part.
  const after = others.length ? `${first}.${rest}` : first
  const { exchange } = scope
  switch (head) {
    case '$url':
      return exchange?.url
    case '$method':
      return exchange?.method
    case '$statusCode':
      return exchange?.statusCode
    case '$self':
      return scope.document.$self
    case '$inputs':
      return at(read(scope.inputs, after))
    case '$outputs':
      return at(read(scope.outputs, after))
    case '$steps':
      return at(read(own(scope.steps, first), rest))
    case '$workflows':
      return at(read(own(scope.workflows, first), rest))
    case '$components':
      return at(read(own(scope.document.components, first), rest))
    case '$sourceDescriptions':
      // `<name>.<workflowId>` is a workflow of that source, which may share its id with one of this document.
      return at(read(scope.workflows, `${head}.${after}`) ?? read(scope.document.sourceDescriptions?.find((source) => source.name === first), rest))
    case '$request':
      return first === 'header' ? header(exchange?.request?.header, rest) : at(read(own(exchange?.request, first.replace(/\[.*/s, '')), bodyPath(first, rest)))
    case '$response':
      return first === 'header' ? header(exchange?.response?.header, rest) : at(read(own(exchange?.response, first.replace(/\[.*/s, '')), bodyPath(first, rest)))
    case '$message':
      return first === 'header' && rest ? header(exchange?.message?.header, rest) : at(read(own(exchange?.message, first.replace(/\[.*/s, '')), bodyPath(first, rest)))
    default:
      return undefined
  }
}

/** `body[0]` + `id` as `[0].id`: a condition may index the body itself. */
const bodyPath = (first: string, rest: string): string => {
  const index = first.indexOf('[')
  return [index < 0 ? '' : first.slice(index), rest].filter(Boolean).join('.')
}

export const asText = (value: unknown): string => (typeof value === 'string' ? value : value === undefined ? '' : JSON.stringify(value))

/**
 * A value of the document with its expressions filled in: a string that is one expression becomes that expression's
 * value, whatever its type; `{$…}` inside a longer string is replaced by its text; Selector Objects are applied;
 * objects and arrays are filled in recursively. `missing` collects the expressions that had no value.
 */
export const fillIn = (value: unknown, scope: RunScope, missing: string[] = []): unknown => {
  if (typeof value === 'string') {
    const segments = splitExpressions(value)
    if (segments.length === 1 && segments[0]!.expression) {
      return evaluated(value.trim(), scope, missing)
    }
    return embed(value, scope, missing)
  }
  const selector = asSelector(value)
  if (selector) {
    const context = evaluated(selector.context, scope, missing)
    const result = select(context, selector.selector, typeName(selector.type))
    if (result === undefined) {
      missing.push(`${selector.context} ${selector.selector}`)
    }
    return result
  }
  if (Array.isArray(value)) {
    return value.map((item) => fillIn(item, scope, missing))
  }
  if (value && typeof value === 'object') {
    return Object.fromEntries(Object.entries(value).map(([key, item]) => [key, fillIn(item, scope, missing)]))
  }
  return value
}

/** Replaces each `{$…}` in a text by its value's text. */
const embed = (text: string, scope: RunScope, missing: string[]): string =>
  text.replace(/\{(\$[^{}]+)\}/g, (match, expression: string) =>
    expressionsIn(expression).length ? asText(evaluated(expression, scope, missing)) : match,
  )

const evaluated = (expression: string, scope: RunScope, missing: string[]): unknown => {
  const result = evaluateExpression(expression, scope)
  if (result === undefined) {
    missing.push(expression)
  }
  return result
}

export const typeName = (type: unknown): string =>
  (typeof type === 'string' ? type : (type as { type?: string } | undefined)?.type) || 'simple'

/** Applies a Selector Object: the only match of a JSONPath or XPath, or all of them when there are more. */
const select = (context: unknown, selector: string, type: string): unknown => {
  if (type === 'jsonpointer') {
    return pointer(context, selector)
  }
  if (type === 'jsonpath') {
    const matches = [...jsonpath.query(selector, context as never)].map((node) => node.value)
    return matches.length > 1 ? matches : matches[0]
  }
  if (type === 'xpath') {
    return context === undefined || context === null ? undefined : selectXPath(selector, context)
  }
  throw new Error(`The runner cannot evaluate ${type} selectors yet`)
}

export type CriterionResult = { condition: string; met: boolean; error?: string }

/** Checks one criterion. One the runner cannot evaluate is not met, and says why: it never passes unnoticed. */
export const checkCriterion = (criterion: ArazzoCriterion, scope: RunScope): CriterionResult => {
  const { condition } = criterion
  try {
    const type = typeName(criterion.type)
    if (type === 'simple') {
      return { condition, met: truthy(evaluateCondition(condition, scope)) }
    }
    if (!criterion.context) {
      throw new Error(`A ${type} criterion needs a context`)
    }
    if (type !== 'regex' && type !== 'jsonpath' && type !== 'xpath') {
      throw new Error(`The runner cannot evaluate ${type} criteria yet`)
    }
    // The expressions embedded in the condition come first. Without its value the condition would be another one.
    const missing: string[] = []
    const filled = embed(condition, scope, missing)
    if (missing.length) {
      throw new Error(`${missing.join(', ')} has no value`)
    }
    const context = evaluateExpression(criterion.context, scope)
    if (type === 'xpath') {
      return { condition, met: context !== undefined && context !== null && matchesXPath(filled, context) }
    }
    // Also when the context has no value, so that an invalid condition is reported as one.
    const matches =
      type === 'regex'
        ? new RegExp(filled).test(asText(context))
        : [...jsonpath.query(filled, (context ?? null) as never)].length > 0
    return { condition, met: context !== undefined && context !== null && matches }
  } catch (error) {
    return { condition, met: false, error: error instanceof Error ? error.message : String(error) }
  }
}

const truthy = (value: unknown): boolean => value !== undefined && value !== null && value !== false && value !== '' && value !== 0

const OPERATOR = /\|\||&&|==|!=|<=|>=|[<>!()]/y
/** All of what looks like a number has to be one: `1x` and `1.2.3` are not. */
const NUMBER = /^-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?$/
const LITERALS = new Map<string, unknown>([['true', true], ['false', false], ['null', null]])

type Token = { operator: string } | { operand: unknown }

/** Where the characters from `start` that `accepts` takes end. */
const skip = (text: string, start: number, accepts: (character: string, index: number) => boolean): number => {
  let end = start
  while (end < text.length && accepts(text[end]!, end)) {
    end++
  }
  return end
}

/** Where the text quoted from `start` ends, after its closing quote; `''` is a quote in it. -1 when it isn't closed. */
const endOfText = (condition: string, start: number): number => {
  let quote = condition.indexOf("'", start + 1)
  while (quote >= 0 && condition[quote + 1] === "'") {
    quote = condition.indexOf("'", quote + 2)
  }
  return quote < 0 ? -1 : quote + 1
}

/** Where the expression from `start` ends: at a space or an operator, unless it is between `[` and `]`, the last of which is at `lastBracket`. */
const endOfExpression = (condition: string, start: number, lastBracket: number): number => {
  let end = start
  while (end < condition.length && !/[\s()=!<>&|,'"]/.test(condition[end]!)) {
    end = condition[end] === '[' && end < lastBracket ? condition.indexOf(']', end) + 1 : end + 1
  }
  return end
}

/**
 * Reads a condition character by character rather than with one regular expression, which takes too long on some
 * conditions nobody would write.
 */
const tokenize = (condition: string, scope: RunScope): Token[] => {
  const tokens: Token[] = []
  const space = (from: number) => skip(condition, from, (character) => /\s/.test(character))
  const lastBracket = condition.lastIndexOf(']')
  let end: number
  for (let start = space(0); start < condition.length; start = space(end)) {
    const unreadable = () => new Error(`Cannot read the condition at “${condition.slice(start).trim()}”`)
    OPERATOR.lastIndex = start
    const operator = OPERATOR.exec(condition)?.[0]
    if (operator) {
      end = start + operator.length
      tokens.push({ operator })
    } else if (condition[start] === "'") {
      end = endOfText(condition, start)
      if (end < 0) {
        throw unreadable()
      }
      tokens.push({ operand: condition.slice(start + 1, end - 1).replace(/''/g, "'") })
    } else if (condition[start] === '$') {
      end = endOfExpression(condition, start, lastBracket)
      const expression = condition.slice(start, end)
      if (end === start + 1) {
        throw unreadable()
      }
      if (!splitExpressions(expression)[0]?.expression) {
        throw new Error(`${expression} is not a Runtime Expression`)
      }
      tokens.push({ operand: evaluateExpression(expression, scope) })
    } else {
      // The sign of an exponent belongs to the number.
      end = skip(condition, start, (character, index) => /[\w.]/.test(character) || (/[+-]/.test(character) && (index === start || /[eE]/.test(condition[index - 1]!))))
      const word = condition.slice(start, end)
      if (LITERALS.has(word)) {
        tokens.push({ operand: LITERALS.get(word) })
      } else if (NUMBER.test(word)) {
        tokens.push({ operand: Number(word) })
      } else {
        throw unreadable()
      }
    }
  }
  return tokens
}

/** Evaluates a `simple` condition: comparisons, `!`, `&&`, `||` and parentheses, over literals and Runtime Expressions. */
const evaluateCondition = (condition: string, scope: RunScope): unknown => {
  const tokens = tokenize(condition, scope)
  let position = 0
  const take = (...operators: string[]): string | undefined => {
    const token = tokens[position]
    if (token && 'operator' in token && operators.includes(token.operator)) {
      position++
      return token.operator
    }
    return undefined
  }
  const primary = (): unknown => {
    if (take('!')) {
      return !truthy(primary())
    }
    if (take('(')) {
      const value = or()
      if (!take(')')) {
        throw new Error('A parenthesis is not closed')
      }
      return value
    }
    const token = tokens[position++]
    if (!token || !('operand' in token)) {
      throw new Error('The condition is incomplete')
    }
    return token.operand
  }
  const comparison = (): unknown => {
    const left = primary()
    const operator = take('==', '!=', '<=', '>=', '<', '>')
    return operator ? compare(left, operator, primary()) : left
  }
  const and = (): unknown => {
    let value = comparison()
    while (take('&&')) {
      const right = comparison()
      value = truthy(value) && truthy(right)
    }
    return value
  }
  const or = (): unknown => {
    let value = and()
    while (take('||')) {
      const right = and()
      value = truthy(value) || truthy(right)
    }
    return value
  }
  const result = or()
  if (position < tokens.length) {
    throw new Error('The condition has more than one expression')
  }
  return result
}

const isNumeric = (value: unknown): boolean => typeof value === 'string' && value.trim() !== '' && !Number.isNaN(Number(value))

/**
 * Strings compare without regard to case (Arazzo §4.7.1); a number and a numeric string (a header) compare as
 * numbers, and so do two numeric strings where the order matters. `null` equals only itself and has no order.
 */
const compare = (left: unknown, operator: string, right: unknown): boolean => {
  let a = left as never
  let b = right as never
  const ordering = operator !== '==' && operator !== '!='
  if (ordering && ((left ?? null) === null || (right ?? null) === null)) {
    return false
  }
  if (ordering && isNumeric(left) && isNumeric(right)) {
    a = Number(left) as never
    b = Number(right) as never
  } else if (typeof left === 'string' && typeof right === 'string') {
    a = left.toLowerCase() as never
    b = right.toLowerCase() as never
  } else if (typeof left === 'number' && typeof right === 'string' && right.trim()) {
    b = Number(right) as never
  } else if (typeof left === 'string' && typeof right === 'number' && left.trim()) {
    a = Number(left) as never
  }
  switch (operator) {
    case '==':
      return (a ?? null) === (b ?? null)
    case '!=':
      return (a ?? null) !== (b ?? null)
    case '<':
      return a < b
    case '<=':
      return a <= b
    case '>':
      return a > b
    default:
      return a >= b
  }
}
