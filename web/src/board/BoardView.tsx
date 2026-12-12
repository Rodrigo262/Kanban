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
import { useState } from 'react'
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
}

/** Which column holds `id`, where `id` is a card id or a column drop zone id. */
function findColumn(columns: Column[], id: UniqueIdentifier) {
  return columns.find((c) => columnDropId(c.id) === id || c.cards.some((card) => card.id === id))
}

/**
 * The board with drag & drop. While a card is dragged, a local copy of the columns
 * follows the pointer across columns; on drop the final place is sent to the API.
 */
export function BoardView({ board, onMoveCard, onAddCard, onAddColumn }: BoardViewProps) {
  const [draft, setDraft] = useState<Column[] | null>(null)
  const [activeId, setActiveId] = useState<string | null>(null)
  const columns = draft ?? board.columns

  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 5 } }),
    useSensor(KeyboardSensor, { coordinateGetter: kanbanKeyboardCoordinates }),
  )

  const activeCard = activeId ? locateCard(board, activeId)?.card : undefined

  const handleDragStart = ({ active }: DragStartEvent) => {
    setActiveId(String(active.id))
    setDraft(board.columns)
  }

  // Moves the card into another column as soon as the pointer is over it.
  const handleDragOver = ({ active, over }: DragOverEvent) => {
    if (!over) return
    setDraft((current) => {
      if (!current) return current
      const from = findColumn(current, active.id)
      const to = findColumn(current, over.id)
      if (!from || !to || from.id === to.id) return current

      const card = from.cards.find((c) => c.id === active.id)!
      const overIndex = to.cards.findIndex((c) => c.id === over.id)
      const index = overIndex >= 0 ? overIndex : to.cards.length

      return current.map((column) => {
        if (column.id === from.id) return { ...column, cards: column.cards.filter((c) => c.id !== card.id) }
        if (column.id === to.id) return { ...column, cards: column.cards.toSpliced(index, 0, card) }
        return column
      })
    })
  }

  const handleDragEnd = ({ active, over }: DragEndEvent) => {
    const cardId = String(active.id)
    const original = locateCard(board, cardId)
    let finalColumns = draft ?? board.columns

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

    setDraft(null)
    setActiveId(null)
    if (!over || !original) return

    const target = findColumn(finalColumns, cardId)!
    const position = target.cards.findIndex((c) => c.id === cardId)
    if (target.id !== original.columnId || position !== original.position) {
      onMoveCard({ cardId, columnId: target.id, position }, original.card.version)
    }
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
          <ColumnLane key={column.id} column={column} onAddCard={onAddCard} />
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
        {activeCard ? <CardFace card={activeCard} lifted /> : null}
      </DragOverlay>
    </DndContext>
  )
}
