import {
  closestCorners,
  DndContext,
  DragOverlay,
  KeyboardSensor,
  PointerSensor,
  useSensor,
  useSensors,
  type DragEndEvent,
  type DragOverEvent,
  type DragStartEvent,
  type UniqueIdentifier,
} from '@dnd-kit/core'
import { arrayMove } from '@dnd-kit/sortable'
import { useMemo, useState } from 'react'
import type { Board, Column } from '../api/types'
import { CardFace } from './CardFace'
import { ColumnLane } from './ColumnLane'
import { columnDropId } from './dropIds'
import { InlineForm } from './InlineForm'
import { kanbanKeyboardCoordinates } from './keyboardCoordinates'
import { locateCard, type CardMove } from './moveCard'

interface BoardViewProps {
  board: Board
  onMoveCard: (move: CardMove, version: number) => void
  onAddCard: (columnId: string, title: string) => Promise<unknown>
  onAddColumn: (title: string) => Promise<unknown>
  onOpenCard: (cardId: string) => void
}

/** Which column holds `id`, where `id` is a card id or a column drop zone id. */
function findColumn(columns: Column[], id: UniqueIdentifier) {
  return columns.find((c) => columnDropId(c.id) === id || c.cards.some((card) => card.id === id))
}

/**
 * The board with drag & drop. While a card is dragged, a local copy of the columns
 * follows the pointer across columns; on drop the final place is sent to the API.
 */
export function BoardView({ board, onMoveCard, onAddCard, onAddColumn, onOpenCard }: BoardViewProps) {
  // Local copy of the columns while dragging. After the drop it is kept only until
  // the cache has a newer board (the optimistic move); keeping it until then avoids
  // a frame where the card jumps back to the column it came from.
  const [draft, setDraft] = useState<{ base: Board; columns: Column[] } | null>(null)
  const [activeId, setActiveId] = useState<string | null>(null)
  const columns = draft && (activeId !== null || draft.base === board) ? draft.columns : board.columns

  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 5 } }),
    // Enter opens a card, so only Space picks one up.
    useSensor(KeyboardSensor, {
      coordinateGetter: kanbanKeyboardCoordinates,
      keyboardCodes: { start: ['Space'], cancel: ['Escape'], end: ['Space', 'Enter'] },
    }),
  )

  const activeCard = activeId ? locateCard(board, activeId)?.card : undefined
  const membersById = useMemo(() => new Map(board.members.map((m) => [m.userId, m])), [board.members])

  const handleDragStart = ({ active }: DragStartEvent) => {
    setActiveId(String(active.id))
    setDraft({ base: board, columns: board.columns })
  }

  // Moves the card into another column as soon as the pointer is over it.
  const handleDragOver = ({ active, over }: DragOverEvent) => {
    if (!over) return
    setDraft((draft) => {
      if (!draft) return draft
      const current = draft.columns
      const from = findColumn(current, active.id)
      const to = findColumn(current, over.id)
      if (!from || !to || from.id === to.id) return draft

      const card = from.cards.find((c) => c.id === active.id)!
      const overIndex = to.cards.findIndex((c) => c.id === over.id)
      const index = overIndex >= 0 ? overIndex : to.cards.length

      return {
        ...draft,
        columns: current.map((column) => {
          if (column.id === from.id) return { ...column, cards: column.cards.filter((c) => c.id !== card.id) }
          if (column.id === to.id) return { ...column, cards: column.cards.toSpliced(index, 0, card) }
          return column
        }),
      }
    })
  }

  const handleDragEnd = ({ active, over }: DragEndEvent) => {
    const cardId = String(active.id)
    const original = locateCard(board, cardId)
    let finalColumns = columns

    const column = findColumn(finalColumns, cardId)
    if (over && column) {
      const from = column.cards.findIndex((c) => c.id === cardId)
      const to = column.cards.findIndex((c) => c.id === over.id)
      if (to >= 0 && from !== to) {
        finalColumns = finalColumns.map((c) =>
          c.id === column.id ? { ...c, cards: arrayMove(c.cards, from, to) } : c,
        )
      }
    }

    setActiveId(null)
    const target = over && original ? findColumn(finalColumns, cardId) : undefined
    const position = target ? target.cards.findIndex((c) => c.id === cardId) : -1
    if (!original || !target || (target.id === original.columnId && position === original.position)) {
      setDraft(null)
      return
    }

    // Show the final place until the optimistic update replaces `board`.
    setDraft({ base: board, columns: finalColumns })
    onMoveCard({ cardId, columnId: target.id, position }, original.card.version)
  }

  const handleDragCancel = () => {
    setDraft(null)
    setActiveId(null)
  }

  return (
    <DndContext
      sensors={sensors}
      collisionDetection={closestCorners}
      onDragStart={handleDragStart}
      onDragOver={handleDragOver}
      onDragEnd={handleDragEnd}
      onDragCancel={handleDragCancel}
    >
      <div className="flex items-start gap-8 overflow-x-auto px-6 pt-2 pb-10 sm:px-10">
        {columns.map((column) => (
          <ColumnLane
            key={column.id}
            column={column}
            membersById={membersById}
            onAddCard={onAddCard}
            onOpenCard={onOpenCard}
          />
        ))}
        <div className="w-72 shrink-0 pt-1">
          <InlineForm
            openLabel={columns.length === 0 ? 'Add your first column' : 'Add a column'}
            submitLabel="Add column"
            inputLabel="Column title"
            placeholder="To do, Doing, Done…"
            onSubmit={onAddColumn}
          />
        </div>
      </div>
      <DragOverlay dropAnimation={{ duration: 180, easing: 'cubic-bezier(0.2, 0, 0, 1)' }}>
        {activeCard ? (
          <CardFace
            card={activeCard}
            assignee={activeCard.assigneeId ? membersById.get(activeCard.assigneeId) : undefined}
            lifted
          />
        ) : null}
      </DragOverlay>
    </DndContext>
  )
}
