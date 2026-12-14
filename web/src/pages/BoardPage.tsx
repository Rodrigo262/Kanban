import { useCallback, useState } from 'react'
import { Link, useParams } from 'react-router'
import { ActivityPanel } from '../activity/ActivityPanel'
import { useAddCard, useAddColumn, useBoard, useMoveCard } from '../api/queries'
import { AccountMenu } from '../auth/AccountMenu'
import { BoardView } from '../board/BoardView'
import { CardDetail } from '../board/CardDetail'
import { MembersPanel } from '../board/MembersPanel'
import { locateCard } from '../board/moveCard'
import { useBoardEvents } from '../realtime/useBoardEvents'

export function BoardPage() {
  const { boardId = '' } = useParams()
  const board = useBoard(boardId)
  const liveStatus = useBoardEvents(boardId)
  const addColumn = useAddColumn(boardId)
  const addCard = useAddCard(boardId)
  const [notice, setNotice] = useState<string | null>(null)
  const [openCardId, setOpenCardId] = useState<string | null>(null)
  const closeCard = useCallback(() => setOpenCardId(null), [])
  const openCard = board.data && openCardId ? locateCard(board.data, openCardId)?.card : undefined
  const moveCard = useMoveCard(boardId, () =>
    setNotice('Someone else moved this card first. The board now shows their change.'),
  )

  return (
    <main className="min-h-dvh">
      <header className="px-6 pt-8 pb-6 sm:px-10">
        <div className="flex items-baseline justify-between gap-4">
          <Link to="/" className="text-sm text-ink-soft hover:text-pen">
            All boards
          </Link>
          <AccountMenu />
        </div>
        <h1 className="mt-1 font-condensed text-5xl leading-none font-extrabold sm:text-6xl">
          {board.data?.name ?? ' '}
        </h1>
      </header>

      {notice ? (
        <div
          role="status"
          className="mx-6 mb-4 flex max-w-xl items-start justify-between gap-4 rounded-[3px] bg-warn-bg px-4 py-3 text-sm text-warn-ink sm:mx-10"
        >
          <p>{notice}</p>
          <button type="button" onClick={() => setNotice(null)} className="font-medium underline">
            Dismiss
          </button>
        </div>
      ) : null}

      {board.isPending ? <p className="px-6 text-ink-soft sm:px-10">Loading board…</p> : null}
      {board.isError ? (
        <p role="alert" className="px-6 text-rule-red sm:px-10">
          The board could not be loaded: {board.error.message}
        </p>
      ) : null}

      {board.data ? (
        <div className="flex flex-col lg:flex-row">
          <div className="min-w-0 flex-1">
            <BoardView
              board={board.data}
              onMoveCard={(move, version) => {
                setNotice(null)
                moveCard.mutate(
                  { move, version },
                  {
                    onError: (error) => {
                      if (!('status' in error) || error.status !== 409)
                        setNotice(`The card could not be moved: ${error.message}`)
                    },
                  },
                )
              }}
              onAddCard={(columnId, title) => addCard.mutateAsync({ columnId, title })}
              onAddColumn={(title) => addColumn.mutateAsync(title)}
              onOpenCard={setOpenCardId}
            />
          </div>
          <div className="px-6 pb-10 sm:px-10 lg:pt-2 lg:pr-10 lg:pl-0">
            <MembersPanel board={board.data} />
            <ActivityPanel boardId={boardId} status={liveStatus} />
          </div>
        </div>
      ) : null}

      {board.data && openCard ? <CardDetail key={openCard.id} board={board.data} card={openCard} onClose={closeCard} /> : null}
    </main>
  )
}
