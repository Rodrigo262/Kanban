import { act, renderHook, waitFor } from '@testing-library/react'
import { http, HttpResponse } from 'msw/http'
import { describe, expect, it, vi } from 'vitest'
import { locateCard } from '../board/moveCard'
import { sampleBoard } from '../test/fixtures'
import { createTestQueryClient, wrapperFor } from '../test/render'
import { server } from '../test/server'
import type { ApiError } from './client'
import { boardKeys, useMoveCard } from './queries'
import type { Board } from './types'

function setup() {
  const queryClient = createTestQueryClient()
  queryClient.setQueryData(boardKeys.detail('b1'), sampleBoard())
  const onConflict = vi.fn<(error: ApiError) => void>()
  const hook = renderHook(() => useMoveCard('b1', onConflict), { wrapper: wrapperFor(queryClient) })
  const board = () => queryClient.getQueryData<Board>(boardKeys.detail('b1'))!
  return { hook, board, onConflict }
}

const move = { move: { cardId: 'a', columnId: 'done', position: 0 }, version: 1 }

describe('useMoveCard', () => {
  it('moves the card at once and sends the version the client had', async () => {
    let sent: unknown
    let release!: () => void
    const answered = new Promise<void>((resolve) => (release = resolve))
    server.use(
      http.post('*/api/boards/b1/cards/a/move', async ({ request }) => {
        sent = await request.json()
        await answered
        return HttpResponse.json({ id: 'a', columnId: 'done', title: 'Card a', description: null, position: 0, version: 2 })
      }),
      http.get('*/api/boards/b1', () => HttpResponse.json(sampleBoard())),
    )
    const { hook, board } = setup()

    act(() => hook.result.current.mutate(move))

    await waitFor(() => expect(locateCard(board(), 'a')?.columnId).toBe('done'))
    release()
    await waitFor(() => expect(hook.result.current.isSuccess).toBe(true))
    expect(sent).toEqual({ columnId: 'done', position: 0, version: 1 })
  })

  it('puts the card back and reports the conflict on 409', async () => {
    server.use(
      http.post('*/api/boards/b1/cards/a/move', () =>
        HttpResponse.json({ title: 'Version conflict', status: 409, currentVersion: 2 }, { status: 409 }),
      ),
      http.get('*/api/boards/b1', () => new Promise<never>(() => {})),
    )
    const { hook, board, onConflict } = setup()

    act(() => hook.result.current.mutate(move))

    await waitFor(() => expect(onConflict).toHaveBeenCalledOnce())
    expect(onConflict.mock.calls[0][0].problem.currentVersion).toBe(2)
    expect(locateCard(board(), 'a')).toMatchObject({ columnId: 'todo', position: 0 })
  })

  it('puts the card back without reporting a conflict on other errors', async () => {
    server.use(
      http.post('*/api/boards/b1/cards/a/move', () => HttpResponse.json({ title: 'Invalid request' }, { status: 400 })),
      http.get('*/api/boards/b1', () => new Promise<never>(() => {})),
    )
    const { hook, board, onConflict } = setup()

    act(() => hook.result.current.mutate(move))

    await waitFor(() => expect(hook.result.current.isError).toBe(true))
    expect(onConflict).not.toHaveBeenCalled()
    expect(locateCard(board(), 'a')?.columnId).toBe('todo')
  })
})
