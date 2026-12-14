import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { getAccessToken } from '../api/client'
import { activityKeys, boardKeys, moveCardKey } from '../api/queries'
import type { ActivityEntry } from '../api/types'

export type LiveStatus = 'connecting' | 'live' | 'offline'

/** What Realtime.Hub sends for every change of a board. */
export interface BoardEventMessage {
  type: string
  boardId: string
  eventId: string
  occurredAt: string
  payload: unknown
}

export const hubPath = '/hubs/boards'

/** Waits before asking Activity.Api again for an event it has not stored yet. */
export const activityRetryDelaysMs = [250, 500, 1000, 2000]

const sleep = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms))

/**
 * Keeps the board and its activity up to date while it is open: joins the board's group
 * in Realtime.Hub and reloads both whenever a change arrives, from this tab or any other.
 */
export function useBoardEvents(boardId: string): LiveStatus {
  const queryClient = useQueryClient()
  const [status, setStatus] = useState<LiveStatus>('connecting')

  useEffect(() => {
    let disposed = false
    const connection = new HubConnectionBuilder()
      // WebSockets cannot send headers: SignalR puts the token in the access_token query string.
      .withUrl(new URL(hubPath, window.location.origin).toString(), { accessTokenFactory: getAccessToken })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()

    // Activity.Api and Realtime.Hub read the same event separately, so the event can reach
    // this page before Activity.Api has stored it. The activity is loaded again until it
    // includes the event (an entry's id is the id of its event), waiting a bit longer each time.
    const refreshActivity = async (eventId?: string) => {
      const key = activityKeys.board(boardId)
      for (const delay of [...activityRetryDelaysMs, null]) {
        await queryClient.invalidateQueries({ queryKey: key })
        const entries = queryClient.getQueryData<ActivityEntry[]>(key)
        if (disposed || !eventId || !entries || entries.some((entry) => entry.id === eventId)) return
        if (delay === null) return
        await sleep(delay)
      }
    }

    const refresh = (eventId?: string) => {
      void refreshActivity(eventId)
      // While a move of ours is in flight, a reload could briefly undo its optimistic
      // update; the move reloads the board itself when it finishes.
      if (queryClient.isMutating({ mutationKey: moveCardKey(boardId) }) === 0) {
        void queryClient.invalidateQueries({ queryKey: boardKeys.detail(boardId) })
      }
    }

    const join = async () => {
      await connection.invoke('JoinBoard', boardId)
      if (!disposed) setStatus('live')
    }

    connection.on('boardEvent', (message: BoardEventMessage) => {
      if (message.boardId === boardId) refresh(message.eventId)
    })
    connection.onreconnecting(() => setStatus('connecting'))
    connection.onreconnected(async () => {
      await join()
      refresh() // changes made while we were away
    })
    connection.onclose(() => {
      if (!disposed) setStatus('offline')
    })

    connection
      .start()
      .then(join)
      .catch(() => {
        if (!disposed) setStatus('offline')
      })

    return () => {
      disposed = true
      void connection.stop()
    }
  }, [boardId, queryClient])

  return status
}
