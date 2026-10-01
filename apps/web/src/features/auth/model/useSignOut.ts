import { useQueryClient } from '@tanstack/react-query'
import { useCallback } from 'react'
import { useNavigate } from 'react-router'
import { routes } from '@/shared/config/routes'
import { signOut } from './sessionStore'

export function useSignOut() {
  const queryClient = useQueryClient()
  const navigate = useNavigate()

  return useCallback(async () => {
    // The session flips to "signed-out" first: a protected page then sends the user to /login without a returnTo (the guard
    // reacts to the flip before any navigation of ours could commit), and pages that need no session are left explicitly.
    await signOut()
    navigate(routes.login, { replace: true })
    queryClient.clear()
  }, [navigate, queryClient])
}
