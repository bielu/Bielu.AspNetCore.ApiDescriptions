import { describe, expect, it } from 'vitest'
import { CLIENT_ID, type Sequence, type SequenceMessage } from '../src/helpers/sequence'
import { GUTTER, HEADER, LANE, layoutSequence, SELF } from '../src/helpers/sequence-layout'

const message = (stepId: string, from: string, to: string, extra: Partial<SequenceMessage> = {}): SequenceMessage => ({
  stepId,
  from,
  to,
  label: `${stepId} call`,
  kind: 'request',
  ...extra,
})

const sequence = (messages: SequenceMessage[], extra: Partial<Sequence> = {}): Sequence => ({
  participants: [
    { id: CLIENT_ID, label: 'Client' },
    { id: 'orders', label: 'orders' },
  ],
  messages,
  stages: [],
  parallels: [],
  ...extra,
})

describe('layoutSequence', () => {
  it('puts each lane in its column, with its lifeline from below the heads to the bottom', () => {
    // Act
    const layout = layoutSequence(sequence([message('create', CLIENT_ID, 'orders')]))

    // Assert
    const [client, orders] = layout.lanes
    expect(client!.lifeline.x).toBe(GUTTER + LANE / 2)
    expect(orders!.lifeline.x).toBe(GUTTER + LANE + LANE / 2)
    expect(orders!.box).toEqual({ x: orders!.lifeline.x - (LANE - 24) / 2, y: 4, width: LANE - 24, height: HEADER - 10 })
    expect(client!.lifeline).toMatchObject({ top: HEADER, bottom: layout.bounds.height - 8 })
    expect(layout.bounds).toEqual({ x: 0, y: 0, width: GUTTER + 2 * LANE, height: layout.bounds.height })
    expect(layout.activations).toEqual([])
  })

  it('runs a message between its lanes\' edges, labelled above its middle, and names the step once', () => {
    // Act
    const layout = layoutSequence(
      sequence([message('create', CLIENT_ID, 'orders'), message('create', 'orders', CLIENT_ID, { kind: 'response' })]),
    )

    // Assert
    const [request, response] = layout.messages
    const [client, orders] = layout.lanes.map((lane) => lane.lifeline.x)
    expect(request!.points).toEqual([
      { x: client! + 4, y: request!.y },
      { x: orders! - 4, y: request!.y },
    ])
    expect(response!.points[0]!.x).toBe(orders! - 4)
    expect(request!.label).toEqual({ x: (client! + orders!) / 2, y: request!.y - 6, anchor: 'middle' })
    expect([request!.first, response!.first]).toEqual([true, false])
    expect(response!.y).toBeGreaterThan(request!.y)
  })

  it('loops a lane\'s call to itself out to the right, labelled beside the loop', () => {
    // Act
    const layout = layoutSequence(sequence([message('check', 'orders', 'orders')]))

    // Assert
    const [self] = layout.messages
    const x = layout.lanes[1]!.lifeline.x
    expect(self!.self).toBe(true)
    expect(self!.points).toEqual([
      { x: x + 4, y: self!.y - 7 },
      { x: x + 4 + SELF, y: self!.y - 7 },
      { x: x + 4 + SELF, y: self!.y + 7 },
      { x: x + 8, y: self!.y + 7 },
    ])
    expect(self!.label).toEqual({ x: x + SELF + 10, y: self!.y + 4, anchor: 'start' })
  })

  it('widens the diagram for the text of a call to itself on the rightmost lane', () => {
    // Act
    const short = layoutSequence(sequence([message('check', 'orders', 'orders', { label: 'ok' })]))
    const long = layoutSequence(sequence([message('check', 'orders', 'orders', { label: 'x'.repeat(36) })]))

    // Assert
    expect(short.bounds.width).toBe(GUTTER + 2 * LANE)
    expect(long.bounds.width).toBeGreaterThan(GUTTER + 2 * LANE)
  })

  it('frames an alt inside a numbered stage, inset, with a dashed line under each later operand\'s condition', () => {
    // Arrange
    const operand = (index: number, guard: string) => ({ alt: 'pay', index, guard })

    // Act
    const layout = layoutSequence(
      sequence(
        [
          message('pay', CLIENT_ID, 'orders', { stage: 'checkout', operand: operand(0, '$statusCode == 200') }),
          message('pay', 'orders', CLIENT_ID, { stage: 'checkout', operand: operand(1, '$statusCode == 402'), kind: 'response' }),
        ],
        { stages: [{ id: 'checkout', workflowId: 'checkout', label: 'Check out' }] },
      ),
    )

    // Assert
    const [stage, alt] = layout.frames
    expect(stage).toMatchObject({ id: 'stage:checkout', kind: 'stage', number: 1, depth: 0, x: 4 })
    expect(stage!.width).toBe(layout.bounds.width - 8)
    expect(alt).toMatchObject({ id: 'alt:pay', kind: 'alt', depth: 1, x: 12, guard: '$statusCode == 200' })
    expect(alt!.separators).toEqual([{ y: expect.any(Number), guard: '$statusCode == 402' }])
    // The inner frame sits inside the outer one, and both contain their messages.
    expect(alt!.y).toBeGreaterThan(stage!.y)
    expect(alt!.y + alt!.height).toBeLessThan(stage!.y + stage!.height)
    for (const row of layout.messages) {
      expect(row.y).toBeGreaterThan(alt!.y)
      expect(row.y).toBeLessThan(alt!.y + alt!.height)
    }
  })

  it('divides a par between its branches', () => {
    // Act
    const layout = layoutSequence(
      sequence([message('a', CLIENT_ID, 'orders'), message('b', CLIENT_ID, 'orders')], {
        parallels: [{ id: 'p', steps: ['a', 'b'] }],
      }),
    )

    // Assert
    const [par] = layout.frames
    expect(par).toMatchObject({ id: 'par:p', kind: 'par', depth: 0 })
    expect(par!.separators).toHaveLength(1)
    expect(par!.separators[0]!.y).toBeGreaterThan(layout.messages[0]!.y)
    expect(par!.separators[0]!.y).toBeLessThan(layout.messages[1]!.y)
  })
})
