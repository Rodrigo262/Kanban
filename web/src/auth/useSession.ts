import { useEffect, useSyncExternalStore } from 'react'
import { refreshSession } from '../api/client'
import { session } from './session'

export function useSession() {
  return useSyncExternalStore(session.subscribe, session.get)
}

/** On page load nobody is signed in yet: try the refresh cookie once to restore the session. */
export function useRestoreSession() {
  useEffect(() => {
    if (session.get().status === 'checking') void refreshSession()
  }, [])
}
