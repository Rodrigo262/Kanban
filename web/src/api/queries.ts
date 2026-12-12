import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { moveCard, type CardMove } from '../board/moveCard'
import { api, ApiError } from './client'
import type { Board } from './types'

export const boardKeys = {
  all: ['boards'] as const,
  detail: (boardId: string) => ['boards', boardId] as const,
}

export const activityKeys = {
  board: (boardId: string) => ['activity', boardId] as const,
}

export const moveCardKey = (boardId: string) => ['moveCard', boardId] as const

export function useBoards() {
  return useQuery({ queryKey: boardKeys.all, queryFn: api.listBoards })
}

export function useBoard(boardId: string) {
  return useQuery({ queryKey: boardKeys.detail(boardId), queryFn: () => api.getBoard(boardId) })
}

export function useActivity(boardId: string) {
  return useQuery({ queryKey: activityKeys.board(boardId), queryFn: () => api.activity(boardId) })
}

export function useCreateBoard() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: api.createBoard,
    onSuccess: (board) => {
      queryClient.setQueryData(boardKeys.detail(board.id), board)
      return queryClient.invalidateQueries({ queryKey: boardKeys.all, exact: true })
    },
  })
}

export function useAddColumn(boardId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (title: string) => api.addColumn(boardId, title),
    onSuccess: (column) =>
      queryClient.setQueryData<Board>(boardKeys.detail(boardId), (board) =>
        board ? { ...board, columns: [...board.columns, column] } : board,
      ),
  })
}

export function useAddCard(boardId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ columnId, title }: { columnId: string; title: string }) => api.addCard(boardId, columnId, title),
    onSuccess: (card) =>
      queryClient.setQueryData<Board>(boardKeys.detail(boardId), (board) =>
        board && {
          ...board,
          columns: board.columns.map((c) => (c.id === card.columnId ? { ...c, cards: [...c.cards, card] } : c)),
        },
      ),
  })
}

/**
 * Moves a card optimistically: the board in the cache changes at once and is put
 * back if the API rejects the move. On a 409 the board is reloaded, because
 * someone else changed the card first.
 */
export function useMoveCard(boardId: string, onConflict: (error: ApiError) => void) {
  const queryClient = useQueryClient()
  const key = boardKeys.detail(boardId)

  return useMutation({
    mutationKey: moveCardKey(boardId),
    mutationFn: ({ move, version }: { move: CardMove; version: number }) =>
      api.moveCard(boardId, move.cardId, { columnId: move.columnId, position: move.position, version }),
    onMutate: async ({ move }) => {
      await queryClient.cancelQueries({ queryKey: key })
      const previous = queryClient.getQueryData<Board>(key)
      if (previous) queryClient.setQueryData(key, moveCard(previous, move))
      return { previous }
    },
    onError: (error, _variables, context) => {
      if (context?.previous) queryClient.setQueryData(key, context.previous)
      if (error instanceof ApiError && error.isConflict) onConflict(error)
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: key }),
  })
}
