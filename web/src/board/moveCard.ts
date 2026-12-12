import type { Board } from '../api/types'

export interface CardMove {
  cardId: string
  columnId: string
  /** Zero-based position in the target column, counted without the moved card. */
  position: number
}

/**
 * Applies a card move to a board the same way Boards.Api does: the card leaves its
 * column, is inserted at `position` in the target column, and both columns are
 * renumbered 0..n-1. The moved card's version goes up by one.
 * Returns the same board when the card does not exist.
 */
export function moveCard(board: Board, move: CardMove): Board {
  const card = board.columns.flatMap((c) => c.cards).find((c) => c.id === move.cardId)
  if (!card || !board.columns.some((c) => c.id === move.columnId)) return board

  const moved = { ...card, columnId: move.columnId, version: card.version + 1 }

  return {
    ...board,
    columns: board.columns.map((column) => {
      const cards = column.cards.filter((c) => c.id !== move.cardId)
      if (column.id === move.columnId) {
        const position = Math.max(0, Math.min(move.position, cards.length))
        cards.splice(position, 0, moved)
      }
      if (cards.length === column.cards.length && column.id !== move.columnId) return column
      return { ...column, cards: cards.map((c, index) => ({ ...c, position: index })) }
    }),
  }
}

/** Where a card currently is: its column and position. */
export function locateCard(board: Board, cardId: string) {
  for (const column of board.columns) {
    const position = column.cards.findIndex((c) => c.id === cardId)
    if (position >= 0) return { columnId: column.id, position, card: column.cards[position] }
  }
  return undefined
}
