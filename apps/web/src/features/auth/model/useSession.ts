import { useSyncExternalStore } from 'react'
import { sessionStore } from './sessionStore'

export function useSession() {
  return useSyncExternalStore(sessionStore.subscribe, sessionStore.getSnapshot, sessionStore.getSnapshot)
}

/** Stable cache key for per-user server data ("anon" when signed out). */
export function useViewerKey() {
  const session = useSession()
  return session.status === 'authenticated' ? session.user.id : 'anon'
}
