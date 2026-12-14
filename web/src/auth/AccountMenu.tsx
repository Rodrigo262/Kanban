import { useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { api } from '../api/client'
import { session } from './session'
import { useSession } from './useSession'

/** Who is signed in, and the way out. */
export function AccountMenu() {
  const current = useSession()
  const queryClient = useQueryClient()
  const navigate = useNavigate()

  if (current.status !== 'signedIn') return null

  const signOut = async () => {
    await api.logout().catch(() => undefined) // signed out locally even if the API is unreachable
    session.signOut()
    queryClient.clear()
    await navigate('/login')
  }

  return (
    <div className="flex items-center gap-3 text-sm">
      <span className="text-ink-soft">{current.user.displayName}</span>
      <button type="button" onClick={signOut} className="text-ink-soft underline underline-offset-2 hover:text-pen">
        Sign out
      </button>
    </div>
  )
}
