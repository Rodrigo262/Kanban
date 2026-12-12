// Shapes returned by Boards.Api (see /openapi/v1.json).

export interface BoardSummary {
  id: string
  name: string
}

export interface Card {
  id: string
  columnId: string
  title: string
  description: string | null
  position: number
  version: number
}

export interface Column {
  id: string
  title: string
  position: number
  cards: Card[]
}

export interface Board {
  id: string
  name: string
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

export interface ProblemDetails {
  title?: string
  detail?: string
  status?: number
  currentVersion?: number
}
