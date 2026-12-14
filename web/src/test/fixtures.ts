import type { AuthResponse, Board, Card, Member } from '../api/types'

export const card = (id: string, columnId: string, position: number, version = 1): Card => ({
  id,
  columnId,
  title: `Card ${id}`,
  description: null,
  position,
  assigneeId: null,
  version,
})

/** "To do" with cards a, b, c and an empty "Done". */
export const me: Member = { userId: 'u-ana', displayName: 'Ana Pérez', email: 'ana@example.com', role: 'Owner' }
export const bea: Member = { userId: 'u-bea', displayName: 'Bea', email: 'bea@example.com', role: 'Member' }

/** What Identity.Api answers when Ana signs in. */
export const anaSignedIn = (): AuthResponse => ({
  accessToken: 'token-ana',
  expiresAt: new Date(Date.now() + 15 * 60_000).toISOString(),
  user: { id: me.userId, email: me.email, displayName: me.displayName },
})

export const sampleBoard = (): Board => ({
  id: 'b1',
  name: 'Website relaunch',
  role: 'Owner',
  members: [me, bea],
  columns: [
    { id: 'todo', title: 'To do', position: 0, cards: [card('a', 'todo', 0), card('b', 'todo', 1), card('c', 'todo', 2)] },
    { id: 'done', title: 'Done', position: 1, cards: [] },
  ],
})
