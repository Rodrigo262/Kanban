import { useSortable } from '@dnd-kit/sortable'
import { CSS } from '@dnd-kit/utilities'
import type { Card, Member } from '../api/types'
import { CardFace } from './CardFace'

interface SortableCardProps {
  card: Card
  assignee?: Member
  onOpen: (cardId: string) => void
}

/**
 * A card that can be dragged (pointer, or Space then arrow keys) and opened
 * (click, or Enter). A drag only starts after 5px, so a click still opens it.
 */
export function SortableCard({ card, assignee, onOpen }: SortableCardProps) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({ id: card.id })

  return (
    <li
      ref={setNodeRef}
      style={{ transform: CSS.Translate.toString(transform), transition }}
      className={`cursor-grab touch-none rounded-[3px] active:cursor-grabbing ${
        isDragging ? 'opacity-35 outline-2 outline-dashed outline-ink-soft' : ''
      }`}
      aria-label={card.title}
      aria-description="Press Enter to open, Space to pick up and move."
      {...attributes}
      {...listeners}
      onClick={() => onOpen(card.id)}
      onKeyDown={(event) => {
        if (event.key === 'Enter' && !isDragging) {
          event.preventDefault()
          onOpen(card.id)
          return
        }
        listeners?.onKeyDown?.(event)
      }}
    >
      <CardFace card={card} assignee={assignee} />
    </li>
  )
}
