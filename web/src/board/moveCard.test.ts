import { describe, expect, it } from 'vitest'
import { sampleBoard } from '../test/fixtures'
import { locateCard, moveCard } from './moveCard'

const titles = (board: ReturnType<typeof sampleBoard>, columnIndex: number) =>
  board.columns[columnIndex].cards.map((c) => `${c.id}@${c.position}`)

describe('moveCard', () => {
  it('reorders a card inside its column and renumbers positions', () => {
    const board = moveCard(sampleBoard(), { cardId: 'c', columnId: 'todo', position: 0 })

    expect(titles(board, 0)).toEqual(['c@0', 'a@1', 'b@2'])
  })

  it('moves a card to another column and renumbers both columns', () => {
    const board = moveCard(sampleBoard(), { cardId: 'a', columnId: 'done', position: 0 })

    expect(titles(board, 0)).toEqual(['b@0', 'c@1'])
    expect(titles(board, 1)).toEqual(['a@0'])
    expect(locateCard(board, 'a')?.card.columnId).toBe('done')
  })

  it('increments only the moved card version, like the API', () => {
    const board = moveCard(sampleBoard(), { cardId: 'c', columnId: 'todo', position: 0 })

    expect(board.columns[0].cards.map((c) => c.version)).toEqual([2, 1, 1])
  })

  it('clamps a position past the end to the last place', () => {
    const board = moveCard(sampleBoard(), { cardId: 'a', columnId: 'todo', position: 10 })

    expect(titles(board, 0)).toEqual(['b@0', 'c@1', 'a@2'])
  })

  it('returns the same board for an unknown card or column', () => {
    const board = sampleBoard()

    expect(moveCard(board, { cardId: 'x', columnId: 'todo', position: 0 })).toBe(board)
    expect(moveCard(board, { cardId: 'a', columnId: 'x', position: 0 })).toBe(board)
  })

  it('does not mutate the original board', () => {
    const board = sampleBoard()

    moveCard(board, { cardId: 'a', columnId: 'done', position: 0 })

    expect(titles(board, 0)).toEqual(['a@0', 'b@1', 'c@2'])
  })
})
