import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { useSession } from './useSession'

/** Shows `children` to signed-in users and sends everyone else to the sign-in page. */
export function RequireAuth({ children }: { children: ReactNode }) {
  const current = useSession()
  const location = useLocation()

  if (current.status === 'checking') return <p className="px-6 py-12 text-ink-soft sm:px-10">Loading…</p>
  if (current.status === 'signedOut') return <Navigate to="/login" replace state={{ from: location.pathname }} />
  return children
}
