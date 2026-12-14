import { useDroppable } from '@dnd-kit/core'
import { SortableContext, verticalListSortingStrategy } from '@dnd-kit/sortable'
import type { Column, Member } from '../api/types'
import { columnDropId } from './dropIds'
import { InlineForm } from './InlineForm'
import { SortableCard } from './SortableCard'

interface ColumnLaneProps {
  column: Column
  membersById: Map<string, Member>
  onAddCard: (columnId: string, title: string) => Promise<unknown>
  onOpenCard: (cardId: string) => void
}

export function ColumnLane({ column, membersById, onAddCard, onOpenCard }: ColumnLaneProps) {
  const { setNodeRef, isOver } = useDroppable({ id: columnDropId(column.id) })
  const headingId = `column-${column.id}`

  return (
    <section aria-labelledby={headingId} className="flex w-72 shrink-0 flex-col">
      <header className="mb-3 flex items-baseline justify-between border-b-2 border-ink pb-1">
        <h2 id={headingId} className="font-condensed text-2xl leading-none font-extrabold">
          {column.title}
        </h2>
        <span className="text-sm text-ink-soft tabular-nums" aria-label={`${column.cards.length} cards`}>
          {column.cards.length}
        </span>
      </header>

      <SortableContext items={column.cards.map((c) => c.id)} strategy={verticalListSortingStrategy}>
        <ul
          ref={setNodeRef}
          className={`flex min-h-24 flex-col gap-2.5 rounded-[3px] p-1 transition-colors ${
            isOver ? 'bg-desk-deep' : ''
          }`}
        >
          {column.cards.map((card) => (
            <SortableCard
              key={card.id}
              card={card}
              assignee={card.assigneeId ? membersById.get(card.assigneeId) : undefined}
              onOpen={onOpenCard}
            />
          ))}
        </ul>
      </SortableContext>

      <div className="mt-2">
        <InlineForm
          openLabel="Add a card"
          submitLabel="Add card"
          inputLabel="Card title"
          placeholder="What needs doing?"
          onSubmit={(title) => onAddCard(column.id, title)}
        />
      </div>
    </section>
  )
}
