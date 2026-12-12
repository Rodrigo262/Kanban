import { KeyboardCode, type KeyboardCoordinateGetter } from '@dnd-kit/core'
import { sortableKeyboardCoordinates } from '@dnd-kit/sortable'
import { columnDropId } from './dropIds'

const isColumn = (id: unknown) => typeof id === 'string' && id.startsWith(columnDropId(''))

/**
 * Keyboard dragging across columns: Left/Right jump to the top of the neighbouring
 * column; Up/Down keep dnd-kit's behaviour of moving between cards in a column.
 * (dnd-kit's default getter only knows about a single list.)
 */
export const kanbanKeyboardCoordinates: KeyboardCoordinateGetter = (event, args) => {
  if (event.code !== KeyboardCode.Left && event.code !== KeyboardCode.Right) {
    return sortableKeyboardCoordinates(event, args)
  }

  const { collisionRect, droppableContainers, droppableRects } = args.context
  if (!collisionRect) return undefined
  event.preventDefault()

  const columnRects = droppableContainers
    .getEnabled()
    .filter((container) => isColumn(container.id))
    .map((container) => droppableRects.get(container.id))
    .filter((rect) => rect !== undefined)
    .toSorted((a, b) => a.left - b.left)

  const target =
    event.code === KeyboardCode.Right
      ? columnRects.find((rect) => rect.left > collisionRect.left + collisionRect.width / 2)
      : columnRects.findLast((rect) => rect.left + rect.width < collisionRect.left + collisionRect.width / 2)

  return target ? { x: target.left, y: target.top } : undefined
}
