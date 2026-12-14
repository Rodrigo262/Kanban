import { Link, useNavigate } from 'react-router'
import { useBoards, useCreateBoard } from '../api/queries'
import { AccountMenu } from '../auth/AccountMenu'
import { InlineForm } from '../board/InlineForm'

export function BoardsPage() {
  const boards = useBoards()
  const createBoard = useCreateBoard()
  const navigate = useNavigate()

  return (
    <main className="mx-auto max-w-3xl px-6 py-12 sm:px-10">
      <div className="flex justify-end">
        <AccountMenu />
      </div>
      <h1 className="mt-2 font-condensed text-6xl leading-none font-extrabold sm:text-7xl">Boards</h1>

      <div className="mt-8 max-w-sm">
        <InlineForm
          tone="primary"
          openLabel="Create a board"
          submitLabel="Create board"
          inputLabel="Board name"
          placeholder="Sprint 12, Website relaunch…"
          onSubmit={async (name) => {
            const board = await createBoard.mutateAsync(name)
            await navigate(`/boards/${board.id}`)
          }}
        />
      </div>

      {boards.isPending ? <p className="mt-10 text-ink-soft">Loading boards…</p> : null}
      {boards.isError ? (
        <p role="alert" className="mt-10 text-rule-red">
          The boards could not be loaded: {boards.error.message}
        </p>
      ) : null}
      {boards.data?.length === 0 ? (
        <p className="mt-10 text-ink-soft">No boards yet. Create one to start planning.</p>
      ) : null}

      {boards.data && boards.data.length > 0 ? (
        <ul className="mt-10 border-t border-ink/25">
          {boards.data.map((board) => (
            <li key={board.id} className="border-b border-ink/25">
              <Link
                to={`/boards/${board.id}`}
                className="block py-3 font-condensed text-3xl font-bold hover:text-pen"
              >
                {board.name}
                {board.role === 'Member' ? (
                  <span className="ml-3 font-sans text-sm font-normal text-ink-soft">shared with you</span>
                ) : null}
              </Link>
            </li>
          ))}
        </ul>
      ) : null}
    </main>
  )
}
