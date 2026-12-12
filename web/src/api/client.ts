import type { ActivityEntry, Board, BoardSummary, Card, Column, ProblemDetails } from './types'

/** A non-2xx response from the API, carrying its Problem Details body when there is one. */
export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails

  constructor(status: number, problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? `Request failed with status ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }

  get isConflict() {
    return this.status === 409
  }
}

async function request<T>(path: string, init?: { method: string; body?: unknown }): Promise<T> {
  // Same-origin URL: Vite (dev) or Nginx (docker) forwards /api to Boards.Api.
  const response = await fetch(new URL(`/api${path}`, window.location.origin), {
    method: init?.method ?? 'GET',
    headers: init?.body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: init?.body === undefined ? undefined : JSON.stringify(init.body),
  })

  if (!response.ok) {
    const problem = (await response.json().catch(() => ({}))) as ProblemDetails
    throw new ApiError(response.status, problem)
  }

  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}

export const api = {
  listBoards: () => request<BoardSummary[]>('/boards'),
  getBoard: (boardId: string) => request<Board>(`/boards/${boardId}`),
  createBoard: (name: string) => request<Board>('/boards', { method: 'POST', body: { name } }),
  addColumn: (boardId: string, title: string) =>
    request<Column>(`/boards/${boardId}/columns`, { method: 'POST', body: { title } }),
  addCard: (boardId: string, columnId: string, title: string) =>
    request<Card>(`/boards/${boardId}/columns/${columnId}/cards`, { method: 'POST', body: { title } }),
  moveCard: (boardId: string, cardId: string, move: { columnId: string; position: number; version: number }) =>
    request<Card>(`/boards/${boardId}/cards/${cardId}/move`, { method: 'POST', body: move }),
  // Served by Activity.Api; the proxy routes /api/activity there.
  activity: (boardId: string) => request<ActivityEntry[]>(`/activity/boards/${boardId}?limit=30`),
}
