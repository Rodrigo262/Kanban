// Shapes returned by the APIs behind the gateway (see each service's /openapi/v1.json).

export type BoardRole = 'Owner' | 'Member'

export interface BoardSummary {
  id: string
  name: string
  role: BoardRole
}

export interface Card {
  id: string
  columnId: string
  title: string
  description: string | null
  position: number
  assigneeId: string | null
  version: number
}

export interface Column {
  id: string
  title: string
  position: number
  cards: Card[]
}

export interface Member {
  userId: string
  displayName: string
  email: string
  role: BoardRole
}

export interface Board {
  id: string
  name: string
  /** The signed-in user's role. */
  role: BoardRole
  members: Member[]
  columns: Column[]
}

/** A line of a board's history, from Activity.Api. */
export interface ActivityEntry {
  id: string
  type: string
  summary: string
  cardId: string | null
  occurredAt: string
}

export interface User {
  id: string
  email: string
  displayName: string
}

/** From Identity.Api. The refresh token is not here: it lives in an httpOnly cookie. */
export interface AuthResponse {
  accessToken: string
  expiresAt: string
  user: User
}

export interface ProblemDetails {
  title?: string
  detail?: string
  status?: number
  currentVersion?: number
  /** Field errors of a validation problem, e.g. { password: ['Use at least 8 characters.'] }. */
  errors?: Record<string, string[]>
}
