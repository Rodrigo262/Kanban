import type { AuthResponse, User } from '../api/types'

export type SessionState =
  | { status: 'checking' }
  | { status: 'signedOut' }
  | { status: 'signedIn'; user: User; accessToken: string; expiresAt: number }

/**
 * The signed-in user and their access token, kept in memory only: a page script can
 * never read the refresh token (httpOnly cookie), and a reload restores the session
 * from that cookie. Lives outside React so the API client can read the token.
 */
let state: SessionState = { status: 'checking' }
const listeners = new Set<() => void>()

function set(next: SessionState) {
  state = next
  listeners.forEach((listener) => listener())
}

export const session = {
  get: () => state,
  subscribe(listener: () => void) {
    listeners.add(listener)
    return () => listeners.delete(listener)
  },
  signIn(auth: AuthResponse) {
    set({ status: 'signedIn', user: auth.user, accessToken: auth.accessToken, expiresAt: Date.parse(auth.expiresAt) })
  },
  signOut() {
    set({ status: 'signedOut' })
  },
  /** Back to the initial state; only tests need it. */
  reset() {
    set({ status: 'checking' })
  },
}
