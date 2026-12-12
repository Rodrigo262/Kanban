import { useEffect, useState } from 'react'
import { useActivity } from '../api/queries'
import type { LiveStatus } from '../realtime/useBoardEvents'
import { relativeTime } from './relativeTime'

const statusText: Record<LiveStatus, string> = {
  live: 'Live',
  connecting: 'Connecting…',
  offline: 'Offline, reload to reconnect',
}

const statusDot: Record<LiveStatus, string> = {
  live: 'bg-pen',
  connecting: 'bg-ink-soft',
  offline: 'bg-rule-red',
}

/** Re-renders every half minute so "2 minutes ago" stays true. */
function useNow(intervalMs = 30_000) {
  const [now, setNow] = useState(() => new Date())
  useEffect(() => {
    const id = setInterval(() => setNow(new Date()), intervalMs)
    return () => clearInterval(id)
  }, [intervalMs])
  return now
}

interface ActivityPanelProps {
  boardId: string
  status: LiveStatus
}

/** The board's history as a ruled log slip, newest first, updated live. */
export function ActivityPanel({ boardId, status }: ActivityPanelProps) {
  const activity = useActivity(boardId)
  const now = useNow()

  return (
    <aside aria-labelledby="activity-heading" className="w-full shrink-0 lg:w-80">
      <header className="mb-3 flex items-baseline justify-between border-b-2 border-ink pb-1">
        <h2 id="activity-heading" className="font-condensed text-2xl leading-none font-extrabold">
          Activity
        </h2>
        <p role="status" className="flex items-center gap-1.5 text-sm text-ink-soft">
          <span className={`inline-block size-2 rounded-full ${statusDot[status]}`} aria-hidden="true" />
          {statusText[status]}
        </p>
      </header>

      <div className="rounded-[3px] bg-paper px-4 py-2 shadow-paper">
        {activity.isPending ? <p className="py-2 text-sm text-ink-soft">Loading activity…</p> : null}
        {activity.isError ? (
          <p role="alert" className="py-2 text-sm text-rule-red">
            The activity could not be loaded: {activity.error.message}
          </p>
        ) : null}
        {activity.data?.length === 0 ? (
          <p className="py-2 text-sm text-ink-soft">Changes to this board will appear here.</p>
        ) : null}

        {activity.data && activity.data.length > 0 ? (
          <ol aria-label="Latest changes" className="max-h-[60vh] overflow-y-auto">
            {activity.data.map((entry) => (
              <li key={entry.id} className="border-b border-rule-blue py-1.5 last:border-b-0">
                <p className="text-sm leading-6">{entry.summary}</p>
                <time dateTime={entry.occurredAt} className="text-xs text-ink-soft">
                  {relativeTime(new Date(entry.occurredAt), now)}
                </time>
              </li>
            ))}
          </ol>
        ) : null}
      </div>
    </aside>
  )
}
