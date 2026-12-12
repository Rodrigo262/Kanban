import type { Board, Card } from '../api/types'

export const card = (id: string, columnId: string, position: number, version = 1): Card => ({
  id,
  columnId,
  title: `Card ${id}`,
  description: null,
  position,
  version,
})

/** "To do" with cards a, b, c and an empty "Done". */
export const sampleBoard = (): Board => ({
  id: 'b1',
  name: 'Website relaunch',
  columns: [
    { id: 'todo', title: 'To do', position: 0, cards: [card('a', 'todo', 0), card('b', 'todo', 1), card('c', 'todo', 2)] },
    { id: 'done', title: 'Done', position: 1, cards: [] },
  ],
})
