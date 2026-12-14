import { useEffect, useId, useState, type FormEvent } from 'react'
import { ApiError } from '../api/client'
import { useCardChanges } from '../api/queries'
import type { Board, Card } from '../api/types'

interface CardDetailProps {
  board: Board
  card: Card
  onClose: () => void
}

const conflictText = 'Someone else changed this card while you had it open. It now shows their version; make your change again.'

/**
 * The card opened up: edit its title and notes, and choose who does it. Every change is sent
 * with the version the user is looking at, so a change made meanwhile by someone else is not
 * silently overwritten: the API answers 409 and the card shows the newer version.
 */
export function CardDetail({ board, card, onClose }: CardDetailProps) {
  const titleId = useId()
  const { update, assign } = useCardChanges(board.id)
  // The version the user is looking at. It does not follow live updates of `card`:
  // a change from someone else must not slip in under the user's edits.
  const [seen, setSeen] = useState(card)
  const [title, setTitle] = useState(card.title)
  const [description, setDescription] = useState(card.description ?? '')
  const [message, setMessage] = useState<{ tone: 'error' | 'info'; text: string } | null>(null)
  // After a 409 the board reloads; the newer card is shown as soon as it arrives.
  const [awaitingLatest, setAwaitingLatest] = useState(false)

  const changedElsewhere = card.version !== seen.version

  // Read while rendering, before the title input takes the focus.
  const [opener] = useState(() => document.activeElement as HTMLElement | null)

  // Esc closes; focus goes back to whatever opened the dialog.
  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => e.key === 'Escape' && onClose()
    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('keydown', onKeyDown)
      opener?.focus()
    }
  }, [onClose, opener])

  const showLatest = (latest: Card) => {
    setSeen(latest)
    setTitle(latest.title)
    setDescription(latest.description ?? '')
  }

  if (awaitingLatest && card.version !== seen.version) {
    setAwaitingLatest(false)
    showLatest(card)
  }

  const handleError = (error: Error) => {
    if (error instanceof ApiError && error.isConflict) {
      setAwaitingLatest(true)
      setMessage({ tone: 'error', text: conflictText })
    } else {
      setMessage({ tone: 'error', text: error.message })
    }
  }

  const save = async (event: FormEvent) => {
    event.preventDefault()
    setMessage(null)
    try {
      const saved = await update.mutateAsync({
        cardId: card.id,
        title: title.trim(),
        description: description.trim() || null,
        version: seen.version,
      })
      showLatest(saved)
      setMessage({ tone: 'info', text: 'Saved.' })
    } catch (e) {
      handleError(e as Error)
    }
  }

  const changeAssignee = async (assigneeId: string | null) => {
    setMessage(null)
    try {
      const saved = await assign.mutateAsync({ cardId: card.id, assigneeId, version: seen.version })
      // Keep unsaved edits of the title and notes; only the version and assignee move on.
      setSeen(saved)
    } catch (e) {
      handleError(e as Error)
    }
  }

  const dirty = title.trim() !== seen.title || (description.trim() || null) !== seen.description

  return (
    <div
      className="fixed inset-0 z-20 flex items-start justify-center overflow-y-auto bg-ink/30 px-4 pt-[10vh] pb-10"
      onMouseDown={(e) => e.target === e.currentTarget && onClose()}
    >
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        className="w-full max-w-lg rounded-[3px] bg-paper px-6 pt-4 pb-6 text-ink shadow-lifted"
      >
        <div className="flex items-baseline justify-between gap-4">
          <h2 id={titleId} className="text-sm text-ink-soft">
            Card in {board.columns.find((c) => c.id === card.columnId)?.title ?? 'this board'}
          </h2>
          <button type="button" onClick={onClose} className="text-sm text-ink-soft underline underline-offset-2 hover:text-pen">
            Close
          </button>
        </div>

        <form onSubmit={save} className="mt-2">
          <label className="sr-only" htmlFor={`${titleId}-title`}>
            Title
          </label>
          <input
            id={`${titleId}-title`}
            autoFocus
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            className="w-full border-0 bg-transparent p-0 text-2xl font-medium focus:ring-0 focus:outline-none"
          />
          <div className="mt-2 h-px bg-rule-red" aria-hidden="true" />

          <label className="sr-only" htmlFor={`${titleId}-notes`}>
            Notes
          </label>
          <textarea
            id={`${titleId}-notes`}
            rows={4}
            value={description}
            placeholder="Notes"
            onChange={(e) => setDescription(e.target.value)}
            className="ruled mt-0 w-full resize-y border-0 bg-transparent px-0 py-0 text-sm leading-6 placeholder:text-ink-soft/70 focus:ring-0 focus:outline-none"
          />

          <div className="mt-5 flex flex-wrap items-end justify-between gap-4">
            <div>
              <label htmlFor={`${titleId}-assignee`} className="block text-sm font-medium">
                Assigned to
              </label>
              <select
                id={`${titleId}-assignee`}
                value={seen.assigneeId ?? ''}
                disabled={assign.isPending}
                onChange={(e) => void changeAssignee(e.target.value || null)}
                className="mt-1 rounded-[3px] border border-ink/20 bg-paper px-2 py-1.5 text-sm focus:border-pen focus:outline-none"
              >
                <option value="">Nobody</option>
                {board.members.map((m) => (
                  <option key={m.userId} value={m.userId}>
                    {m.displayName}
                  </option>
                ))}
              </select>
            </div>
            <button
              type="submit"
              disabled={!dirty || !title.trim() || update.isPending}
              className="rounded-[3px] bg-pen px-4 py-2 text-sm font-medium text-paper hover:bg-pen/90 disabled:opacity-50"
            >
              Save changes
            </button>
          </div>
        </form>

        {message ? (
          <p
            role={message.tone === 'error' ? 'alert' : 'status'}
            className={`mt-4 rounded-[3px] px-3 py-2 text-sm ${
              message.tone === 'error' ? 'bg-warn-bg text-warn-ink' : 'text-ink-soft'
            }`}
          >
            {message.text}
          </p>
        ) : changedElsewhere ? (
          <p role="status" className="mt-4 rounded-[3px] bg-warn-bg px-3 py-2 text-sm text-warn-ink">
            Someone else just changed this card. Saving now will be refused;{' '}
            <button type="button" onClick={() => showLatest(card)} className="font-medium underline">
              show their version
            </button>
            .
          </p>
        ) : null}
      </div>
    </div>
  )
}
