import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

const refreshSession = vi.fn()
vi.mock('../api/authApi', () => ({ refreshSession: () => refreshSession(), logout: vi.fn() }))

const user = { id: '00000000-0000-4000-8000-000000000001', email: 'a@b.co', displayName: 'A', onboardingCompleted: true }
const authResponse = (token: string, expiresAt = '2030-01-01T00:00:00Z') => ({
  accessToken: token,
  accessTokenExpiresAtUtc: expiresAt,
  user,
})

/** Fresh module graph per test (the store is a module singleton); ApiError must come from the same graph. */
async function loadStore() {
  vi.resetModules()
  const [store, { ApiError }] = await Promise.all([import('./sessionStore'), import('@/shared/api/httpClient')])
  return { ...store, ApiError }
}

beforeEach(() => {
  refreshSession.mockReset()
  // Cross-tab Web Locks are a browser concern (Node's experimental implementation interferes with mocks).
  vi.stubGlobal('navigator', {})
})

afterEach(() => vi.unstubAllGlobals())

describe('sessionStore', () => {
  it('shares one refresh request between concurrent callers', async () => {
    const store = await loadStore()
    refreshSession.mockResolvedValue(authResponse('t1'))

    const [a, b] = await Promise.all([store.refreshAccessToken(), store.refreshAccessToken()])

    expect(a).toBe('t1')
    expect(b).toBe('t1')
    expect(refreshSession).toHaveBeenCalledTimes(1)
    expect(store.sessionStore.getSnapshot()).toMatchObject({ status: 'authenticated', accessToken: 't1' })
  })

  it('marks an established session as expired when refresh is rejected', async () => {
    const store = await loadStore()
    store.signIn(authResponse('t1'))
    refreshSession.mockRejectedValue(new store.ApiError(401, 'Invalid refresh token.'))

    await expect(store.refreshAccessToken()).resolves.toBeNull()
    expect(store.sessionStore.getSnapshot()).toEqual({ status: 'anonymous', reason: 'expired' })
  })

  it('marks a deliberate sign-out so guards can send the user straight to login, and clears the mark once there', async () => {
    const store = await loadStore()
    store.signIn(authResponse('t1'))

    await store.signOut()
    expect(store.sessionStore.getSnapshot()).toEqual({ status: 'anonymous', reason: 'signed-out' })

    store.acknowledgeSignOut()
    expect(store.sessionStore.getSnapshot()).toEqual({ status: 'anonymous' })
  })

  it('leaves other states alone when a sign-out is acknowledged', async () => {
    const store = await loadStore()
    store.signIn(authResponse('t1'))
    store.acknowledgeSignOut()
    expect(store.sessionStore.getSnapshot()).toMatchObject({ status: 'authenticated' })

    refreshSession.mockRejectedValue(new store.ApiError(401, 'Invalid refresh token.'))
    await store.refreshAccessToken()
    store.acknowledgeSignOut()
    expect(store.sessionStore.getSnapshot()).toEqual({ status: 'anonymous', reason: 'expired' })
  })

  it('refreshes proactively when the access token is about to expire', async () => {
    const store = await loadStore()
    store.signIn(authResponse('old', new Date(Date.now() + 5_000).toISOString()))
    refreshSession.mockResolvedValue(authResponse('new'))

    await expect(store.getAccessToken()).resolves.toBe('new')
    expect(store.getAccessToken()).toBe('new') // fresh token is returned synchronously
    expect(refreshSession).toHaveBeenCalledTimes(1)
  })

  it('retries a transiently failing restore instead of dropping the session', async () => {
    const store = await loadStore()
    refreshSession
      .mockRejectedValueOnce(new store.ApiError(429, 'Too Many Requests'))
      .mockRejectedValueOnce(new store.ApiError(503, 'Service Unavailable'))
      .mockResolvedValue(authResponse('t1'))

    store.restoreSession([0, 0])
    await vi.waitFor(() => expect(store.sessionStore.getSnapshot()).toMatchObject({ status: 'authenticated', accessToken: 't1' }))
    expect(refreshSession).toHaveBeenCalledTimes(3)
  })

  it('falls back to a guest view once transient restore retries are exhausted', async () => {
    const store = await loadStore()
    refreshSession.mockRejectedValue(new TypeError('Failed to fetch'))

    store.restoreSession([0])
    await vi.waitFor(() => expect(store.sessionStore.getSnapshot()).toEqual({ status: 'anonymous' }))
    expect(refreshSession).toHaveBeenCalledTimes(2)
  })

  it('restores to anonymous (not expired) when there is no session cookie', async () => {
    const store = await loadStore()
    refreshSession.mockRejectedValue(new store.ApiError(401, 'Invalid refresh token.'))

    store.restoreSession()
    await vi.waitFor(() => expect(store.sessionStore.getSnapshot()).toEqual({ status: 'anonymous' }))
  })
})
