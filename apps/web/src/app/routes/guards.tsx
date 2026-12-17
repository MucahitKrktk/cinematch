import { useEffect } from 'react'
import { Navigate, Outlet, useLocation, useSearchParams } from 'react-router'
import { loginRedirectFor, onboardingPathFor, safeReturnTo } from '@/features/auth/model/returnTo'
import { acknowledgeSignOut } from '@/features/auth/model/sessionStore'
import { useSession } from '@/features/auth/model/useSession'
import { MemberGate } from '@/features/auth/ui/MemberGate'
import { SessionSplash } from '@/features/auth/ui/SessionSplash'
import { routes } from '@/shared/config/routes'
import { useDocumentTitle } from '../layout/useDocumentTitle'

/** Holds rendering until the refresh cookie has been exchanged (or rejected) so guards decide once. */
export function SessionBoundary() {
  useDocumentTitle()
  return useSession().status === 'loading' ? <SessionSplash /> : <Outlet />
}

/** Login/register: signed-in users continue to onboarding or where they were heading. */
export function GuestOnly() {
  const session = useSession()
  const [params] = useSearchParams()
  // Arriving at login/register ends the "just signed out" state.
  useEffect(() => {
    if (session.status === 'anonymous') acknowledgeSignOut()
  }, [session])
  if (session.status !== 'authenticated') return <Outlet />
  // New accounts pass through onboarding first, then still land where they were heading.
  const target = session.user.onboardingCompleted ? safeReturnTo(params.get('returnTo')) : onboardingPathFor(params.get('returnTo'))
  return <Navigate to={target} replace />
}

export function RequireAuth() {
  const session = useSession()
  const location = useLocation()
  if (session.status === 'authenticated') return <Outlet />
  // Someone who was signed in (signed out just now, or the session ran out) goes to the login screen. A plain guest
  // stays in the app and sees what the area is for: browsing without an account is a supported way to use CineMatch.
  if (session.status === 'anonymous' && session.reason) return <Navigate to={loginRedirectFor(session, location.pathname + location.search)} replace />
  return <MemberGate />
}

/** Signed-in users must finish taste onboarding before the personalised app; guests pass through. */
export function RequireOnboarded() {
  const session = useSession()
  const location = useLocation()
  if (session.status === 'authenticated' && !session.user.onboardingCompleted) {
    return <Navigate to={onboardingPathFor(location.pathname + location.search)} replace />
  }
  return <Outlet />
}

export function OnboardingGate() {
  const session = useSession()
  const [params] = useSearchParams()
  if (session.status !== 'authenticated') return <Navigate to={routes.login} replace />
  if (session.user.onboardingCompleted) return <Navigate to={safeReturnTo(params.get('returnTo'), routes.home)} replace />
  return <Outlet />
}
