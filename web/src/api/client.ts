import { session } from '../auth/session'
import type { ActivityEntry, AuthResponse, Board, BoardSummary, Card, Column, Member, ProblemDetails } from './types'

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

type RequestInit = { method?: string; body?: unknown; retryOn401?: boolean }

async function send(path: string, init: RequestInit) {
  const current = session.get()
  const headers: Record<string, string> = {}
  if (init.body !== undefined) headers['Content-Type'] = 'application/json'
  if (current.status === 'signedIn') headers.Authorization = `Bearer ${current.accessToken}`

  // Same-origin URL: Vite (dev) or Nginx (docker) forwards /api to the gateway. Same-origin
  // requests carry the refresh cookie, which only /api/auth accepts.
  return fetch(new URL(`/api${path}`, window.location.origin), {
    method: init.method ?? 'GET',
    headers,
    body: init.body === undefined ? undefined : JSON.stringify(init.body),
  })
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  let response = await send(path, init)

  // The access token expired (15 minutes): get a new one with the refresh cookie and retry once.
  if (response.status === 401 && init.retryOn401 !== false && session.get().status === 'signedIn') {
    if (await refreshSession()) response = await send(path, init)
  }

  if (!response.ok) {
    const problem = (await response.json().catch(() => ({}))) as ProblemDetails
    if (response.status === 401 && init.retryOn401 !== false) session.signOut()
    throw new ApiError(response.status, problem)
  }

  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}

let refreshing: Promise<boolean> | null = null

/**
 * Swaps the refresh cookie for a new access token. Concurrent callers share one request:
 * the refresh token rotates on every use, so two refreshes at once would revoke the session.
 */
export function refreshSession(): Promise<boolean> {
  refreshing ??= (async () => {
    try {
      const auth = await request<AuthResponse>('/auth/refresh', { method: 'POST', retryOn401: false })
      session.signIn(auth)
      return true
    } catch {
      session.signOut()
      return false
    } finally {
      refreshing = null
    }
  })()
  return refreshing
}

/** A valid access token, refreshed first if it expires within 30 seconds (used by SignalR). */
export async function getAccessToken(): Promise<string> {
  let current = session.get()
  if (current.status === 'signedIn' && current.expiresAt - Date.now() < 30_000) {
    await refreshSession()
    current = session.get()
  }
  return current.status === 'signedIn' ? current.accessToken : ''
}

export const api = {
  register: (body: { email: string; password: string; displayName: string }) =>
    request<AuthResponse>('/auth/register', { method: 'POST', body, retryOn401: false }),
  login: (body: { email: string; password: string }) =>
    request<AuthResponse>('/auth/login', { method: 'POST', body, retryOn401: false }),
  logout: () => request<void>('/auth/logout', { method: 'POST', retryOn401: false }),

  listBoards: () => request<BoardSummary[]>('/boards'),
  getBoard: (boardId: string) => request<Board>(`/boards/${boardId}`),
  createBoard: (name: string) => request<Board>('/boards', { method: 'POST', body: { name } }),
  addMember: (boardId: string, email: string) =>
    request<Member>(`/boards/${boardId}/members`, { method: 'POST', body: { email } }),
  removeMember: (boardId: string, userId: string) =>
    request<void>(`/boards/${boardId}/members/${userId}`, { method: 'DELETE' }),
  addColumn: (boardId: string, title: string) =>
    request<Column>(`/boards/${boardId}/columns`, { method: 'POST', body: { title } }),
  addCard: (boardId: string, columnId: string, title: string) =>
    request<Card>(`/boards/${boardId}/columns/${columnId}/cards`, { method: 'POST', body: { title } }),
  updateCard: (boardId: string, cardId: string, body: { title: string; description: string | null; version: number }) =>
    request<Card>(`/boards/${boardId}/cards/${cardId}`, { method: 'PUT', body }),
  moveCard: (boardId: string, cardId: string, move: { columnId: string; position: number; version: number }) =>
    request<Card>(`/boards/${boardId}/cards/${cardId}/move`, { method: 'POST', body: move }),
  assignCard: (boardId: string, cardId: string, body: { assigneeId: string | null; version: number }) =>
    request<Card>(`/boards/${boardId}/cards/${cardId}/assign`, { method: 'POST', body }),
  // Served by Activity.Api; the gateway routes /api/activity there.
  activity: (boardId: string) => request<ActivityEntry[]>(`/activity/boards/${boardId}?limit=30`),
}
