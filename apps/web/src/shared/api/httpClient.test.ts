import { afterEach, describe, expect, it, vi } from 'vitest'
import { z } from 'zod'
import { ApiError, apiRequest, connectAuth, parseRetryAfter } from './httpClient'

const json = (status: number, body: unknown) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

function mockFetch(...responses: Response[]) {
  const fetchMock = vi.fn<typeof fetch>()
  responses.forEach((r) => fetchMock.mockResolvedValueOnce(r))
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

const authHeader = (call: Parameters<typeof fetch> | undefined) =>
  (call?.[1]?.headers as Record<string, string> | undefined)?.Authorization

afterEach(() => {
  vi.unstubAllGlobals()
  connectAuth(undefined)
})

describe('apiRequest', () => {
  it('refreshes once on 401 and retries with the new token', async () => {
    const fetchMock = mockFetch(json(401, {}), json(200, { ok: true }))
    const refresh = vi.fn().mockResolvedValue('fresh')
    connectAuth({ getAccessToken: () => 'stale', refreshAccessToken: refresh })

    await expect(apiRequest('/me', z.object({ ok: z.boolean() }))).resolves.toEqual({ ok: true })

    expect(refresh).toHaveBeenCalledTimes(1)
    expect(authHeader(fetchMock.mock.calls[0])).toBe('Bearer stale')
    expect(authHeader(fetchMock.mock.calls[1])).toBe('Bearer fresh')
  })

  it('surfaces 401 when the session cannot be refreshed', async () => {
    mockFetch(json(401, { title: 'Unauthorized' }))
    connectAuth({ getAccessToken: () => 'stale', refreshAccessToken: () => Promise.resolve(null) })

    await expect(apiRequest('/me', z.unknown())).rejects.toMatchObject({ status: 401 })
  })

  it('does not attempt a refresh for anonymous calls', async () => {
    const fetchMock = mockFetch(json(401, {}))
    const refresh = vi.fn()
    connectAuth({ getAccessToken: () => null, refreshAccessToken: refresh })

    await expect(apiRequest('/home', z.unknown())).rejects.toBeInstanceOf(ApiError)
    expect(refresh).not.toHaveBeenCalled()
    expect(authHeader(fetchMock.mock.calls[0])).toBeUndefined()
  })
})

describe('Retry-After', () => {
  it('is exposed on the error of a throttled request', async () => {
    mockFetch(new Response(JSON.stringify({ title: 'Too many requests' }), { status: 429, headers: { 'Content-Type': 'application/problem+json', 'Retry-After': '889' } }))

    await expect(apiRequest('/auth/login', z.unknown(), { anonymous: true })).rejects.toMatchObject({ status: 429, retryAfterSeconds: 889 })
  })

  it('accepts seconds or an HTTP date and ignores anything else', () => {
    const now = Date.parse('2026-09-24T10:00:00Z')
    expect(parseRetryAfter('42', now)).toBe(42)
    expect(parseRetryAfter('Thu, 24 Sep 2026 10:02:30 GMT', now)).toBe(150)
    expect(parseRetryAfter('soon', now)).toBeUndefined()
    expect(parseRetryAfter(null, now)).toBeUndefined()
  })
})
