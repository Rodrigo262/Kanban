import { act, renderHook, waitFor } from '@testing-library/react'
import { http, HttpResponse } from 'msw/http'
import { describe, expect, it } from 'vitest'
import { boardKeys, moveCardKey, useActivity } from '../api/queries'
import { FakeHubConnection } from '../test/fakeSignalR'
import { sampleBoard } from '../test/fixtures'
import { createTestQueryClient, wrapperFor } from '../test/render'
import { server } from '../test/server'
import { useBoardEvents } from './useBoardEvents'

function setup() {
  const requests = { board: 0, activity: 0 }
  server.use(
    http.get('*/api/boards/b1', () => {
      requests.board++
      return HttpResponse.json(sampleBoard())
    }),
    http.get('*/api/activity/boards/b1', () => {
      requests.activity++
      return HttpResponse.json([])
    }),
  )
  const queryClient = createTestQueryClient()
  // The page has both queries active; observe them so invalidation refetches.
  queryClient.setQueryData(boardKeys.detail('b1'), sampleBoard())
  const hook = renderHook(() => useBoardEvents('b1'), { wrapper: wrapperFor(queryClient) })
  return { hook, queryClient, requests }
}

const event = (boardId: string) => ({ type: 'CardMoved', boardId, eventId: 'e1', occurredAt: '', payload: {} })

describe('useBoardEvents', () => {
  it('connects to the hub, joins the board and reports it is live', async () => {
    const { hook } = setup()

    await waitFor(() => expect(hook.result.current).toBe('live'))
    const connection = FakeHubConnection.latest()
    expect(connection.url).toBe('http://localhost:3000/hubs/boards')
    expect(connection.invoked).toEqual([{ method: 'JoinBoard', args: ['b1'] }])
  })

  it('reloads the board and its activity when a change of that board arrives', async () => {
    const { hook, queryClient } = setup()
    await waitFor(() => expect(hook.result.current).toBe('live'))

    act(() => FakeHubConnection.latest().emit('boardEvent', event('b1')))

    expect(queryClient.getQueryState(boardKeys.detail('b1'))?.isInvalidated).toBe(true)
    expect(queryClient.getQueryState(['activity', 'b1'])).toBeUndefined() // nothing cached yet, nothing to reload
  })

  it('loads the activity again until it includes the event that arrived', async () => {
    // Activity.Api stores the event only after the second request.
    let activityRequests = 0
    server.use(
      http.get('*/api/activity/boards/b1', () => {
        activityRequests++
        const stored = { id: 'e1', type: 'CardMoved', summary: 'Ana moved “Login”', cardId: null, occurredAt: '' }
        return HttpResponse.json(activityRequests >= 3 ? [stored] : [])
      }),
    )
    const queryClient = createTestQueryClient()
    const hook = renderHook(() => ({ status: useBoardEvents('b1'), activity: useActivity('b1') }), {
      wrapper: wrapperFor(queryClient),
    })
    await waitFor(() => expect(hook.result.current.status).toBe('live'))
    await waitFor(() => expect(hook.result.current.activity.data).toEqual([]))

    act(() => FakeHubConnection.latest().emit('boardEvent', event('b1')))

    await waitFor(() => expect(hook.result.current.activity.data?.map((e) => e.id)).toEqual(['e1']), { timeout: 3000 })
    expect(activityRequests).toBe(3)
  })

  it('ignores changes of other boards', async () => {
    const { hook, queryClient } = setup()
    await waitFor(() => expect(hook.result.current).toBe('live'))

    act(() => FakeHubConnection.latest().emit('boardEvent', event('other')))

    expect(queryClient.getQueryState(boardKeys.detail('b1'))?.isInvalidated).toBe(false)
  })

  it('does not reload the board while one of our moves is in flight', async () => {
    const { hook, queryClient } = setup()
    await waitFor(() => expect(hook.result.current).toBe('live'))
    const pending = queryClient.getMutationCache().build(queryClient, {
      mutationKey: moveCardKey('b1'),
      mutationFn: () => new Promise(() => {}),
    })
    void pending.execute(undefined)

    act(() => FakeHubConnection.latest().emit('boardEvent', event('b1')))

    expect(queryClient.getQueryState(boardKeys.detail('b1'))?.isInvalidated).toBe(false)
  })

  it('shows the reconnection and joins the board again when it is back', async () => {
    const { hook } = setup()
    await waitFor(() => expect(hook.result.current).toBe('live'))
    const connection = FakeHubConnection.latest()

    act(() => connection.simulateReconnecting())
    expect(hook.result.current).toBe('connecting')

    await act(() => connection.simulateReconnected())
    expect(hook.result.current).toBe('live')
    expect(connection.invoked.filter((i) => i.method === 'JoinBoard')).toHaveLength(2)
  })

  it('reports offline when the connection closes, and disconnects on unmount', async () => {
    const { hook } = setup()
    await waitFor(() => expect(hook.result.current).toBe('live'))
    const connection = FakeHubConnection.latest()

    act(() => connection.simulateClose())
    expect(hook.result.current).toBe('offline')

    hook.unmount()
    expect(connection.stopped).toBe(true)
  })
})
