import { useSortable } from '@dnd-kit/sortable'
import { CSS } from '@dnd-kit/utilities'
import type { Card } from '../api/types'
import { CardFace } from './CardFace'

export function SortableCard({ card }: { card: Card }) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({ id: card.id })

  return (
    <li
      ref={setNodeRef}
      style={{ transform: CSS.Translate.toString(transform), transition }}
      className={`cursor-grab touch-none rounded-[3px] active:cursor-grabbing ${
        isDragging ? 'opacity-35 outline-2 outline-dashed outline-ink-soft' : ''
      }`}
      aria-label={card.title}
      {...attributes}
      {...listeners}
    >
      <CardFace card={card} />
    </li>
  )
}
