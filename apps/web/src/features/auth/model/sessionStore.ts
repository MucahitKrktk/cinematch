import { ApiError, connectAuth } from '@/shared/api/httpClient'
import { logout as logoutRequest, refreshSession, type AuthResponse, type User } from '../api/authApi'

export type SessionState =
  | { status: 'loading' }
  /** `expired`: the server ended the session. `signed-out`: the user just chose to sign out (see `acknowledgeSignOut`). */
  | { status: 'anonymous'; reason?: 'expired' | 'signed-out' }
  | { status: 'authenticated'; user: User; accessToken: string; expiresAt: number }

const REFRESH_LOCK = 'cinematch-auth-refresh'
/** Refresh proactively this long before expiry so requests never leave with a dying token. */
const EXPIRY_MARGIN_MS = 30_000
const CHANNEL = 'cinematch-auth'
/** Waits before retrying a session restore that failed transiently (429, 5xx, offline). */
const RESTORE_RETRY_DELAYS_MS = [1_000, 3_000]

let state: SessionState = { status: 'loading' }
const listeners = new Set<() => void>()
let inflightRefresh: Promise<string | null> | null = null
let restoreStarted = false

function setState(next: SessionState) {
  state = next
  listeners.forEach((listener) => listener())
}

/* ---------- React binding (useSyncExternalStore) ---------- */

export const sessionStore = {
  subscribe(listener: () => void) {
    listeners.add(listener)
    return () => listeners.delete(listener)
  },
  getSnapshot: () => state,
}

/* ---------- Actions ---------- */

export function signIn(response: AuthResponse) {
  setState({
    status: 'authenticated',
    user: response.user,
    accessToken: response.accessToken,
    expiresAt: Date.parse(response.accessTokenExpiresAtUtc),
  })
}

export function updateUser(user: User) {
  if (state.status === 'authenticated') setState({ ...state, user })
}

/**
 * Exchanges the refresh cookie for a new access token. Concurrent callers share one request,
 * and a Web Lock serialises refreshes across tabs so rotation never looks like token reuse.
 */
export function refreshAccessToken(): Promise<string | null> {
  inflightRefresh ??= withCrossTabLock(async () => {
    const wasAuthenticated = state.status === 'authenticated'
    try {
      const response = await refreshSession()
      signIn(response)
      return response.accessToken
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) {
        setState(wasAuthenticated ? { status: 'anonymous', reason: 'expired' } : { status: 'anonymous' })
        return null
      }
      throw error
    }
  }).finally(() => {
    inflightRefresh = null
  })
  return inflightRefresh
}

/** Token for the next request; refreshes first when it expires within the margin. */
export function getAccessToken(): string | null | Promise<string | null> {
  if (state.status !== 'authenticated') return null
  return state.expiresAt - Date.now() > EXPIRY_MARGIN_MS ? state.accessToken : refreshAccessToken()
}

/**
 * Session restore on page load: the httpOnly cookie is the only persisted credential. A rate-limited, failing or
 * unreachable API is retried a few times before falling back to a guest view, so a transient 429/5xx never
 * signs a valid session out (the cookie itself is untouched either way).
 */
export function restoreSession(retryDelays: readonly number[] = RESTORE_RETRY_DELAYS_MS) {
  if (restoreStarted) return
  restoreStarted = true
  connectAuth({ getAccessToken, refreshAccessToken })
  listenToOtherTabs()
  void (async () => {
    for (let attempt = 0; ; attempt++) {
      try {
        await refreshAccessToken()
        return
      } catch {
        const delay = retryDelays[attempt]
        if (delay === undefined || state.status !== 'loading') break
        await new Promise((resolve) => setTimeout(resolve, delay))
      }
    }
    if (state.status === 'loading') setState({ status: 'anonymous' })
  })()
}

export async function signOut() {
  try {
    await logoutRequest()
  } catch {
    // The local session is cleared regardless; the server token expires on its own.
  } finally {
    setState({ status: 'anonymous', reason: 'signed-out' })
    broadcast('signed-out')
  }
}

/** The sign-out has reached the login screen: later visits to protected pages are ordinary guest visits again. */
export function acknowledgeSignOut() {
  if (state.status === 'anonymous' && state.reason === 'signed-out') setState({ status: 'anonymous' })
}

/* ---------- Cross-tab coordination ---------- */

function withCrossTabLock<T>(task: () => Promise<T>): Promise<T> {
  const locks = typeof navigator !== 'undefined' ? navigator.locks : undefined
  return locks ? locks.request(REFRESH_LOCK, task) : task()
}

let channel: BroadcastChannel | undefined

function broadcast(message: 'signed-out') {
  channel?.postMessage(message)
}

function listenToOtherTabs() {
  if (typeof window === 'undefined' || typeof BroadcastChannel === 'undefined') return
  channel = new BroadcastChannel(CHANNEL)
  channel.onmessage = (event: MessageEvent<unknown>) => {
    if (event.data === 'signed-out' && state.status === 'authenticated') setState({ status: 'anonymous' })
  }
}
