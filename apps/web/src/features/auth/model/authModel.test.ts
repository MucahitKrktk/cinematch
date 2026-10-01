import { describe, expect, it } from 'vitest'
import { ApiError } from '@/shared/api/httpClient'
import { toAuthError } from './authErrors'
import { initials } from './initials'
import { loginPathFor, loginRedirectFor, onboardingPathFor, safeReturnTo } from './returnTo'

describe('safeReturnTo', () => {
  it.each([
    ['/library/watched', '/library/watched'],
    ['//evil.com', '/'],
    ['/\\evil.com', '/'],
    ['https://evil.com', '/'],
    ['/\t/evil.com', '/'],
    ['/\n/evil.com', '/'],
    ['/\r//evil.com', '/'],
    ['/%2F%2Fevil.com', '/%2F%2Fevil.com'],
    ['/discover?mood=dark#top', '/discover?mood=dark#top'],
    [null, '/'],
  ])('%s → %s', (input, expected) => expect(safeReturnTo(input)).toBe(expected))

  it('carries a safe return path through onboarding', () => {
    expect(onboardingPathFor('/movie/1?x=1')).toBe('/onboarding?returnTo=%2Fmovie%2F1%3Fx%3D1')
    expect(onboardingPathFor('//evil.com')).toBe('/onboarding')
    expect(onboardingPathFor(null)).toBe('/onboarding')
  })

  it('builds login links with an encoded return path', () =>
    expect(loginPathFor('/library/watched?x=1')).toBe('/login?returnTo=%2Flibrary%2Fwatched%3Fx%3D1'))
})

describe('toAuthError', () => {
  it('maps bad credentials', () =>
    expect(toAuthError(new ApiError(401, 'x'), 'login').message).toBe('E-posta veya şifre hatalı.'))

  it('maps duplicate email to the email field', () =>
    expect(toAuthError(new ApiError(409, 'x'), 'register').fields.email).toBeDefined())

  it('maps server validation fields', () => {
    const error = new ApiError(400, 'x', { errors: { password: ['too short'], unknown: ['?'] } })
    expect(Object.keys(toAuthError(error, 'register').fields)).toEqual(['password'])
  })

  it('tells how long to wait from the API Retry-After header', () => {
    expect(toAuthError(new ApiError(429, 'x', undefined, 889), 'login').message).toBe('Çok fazla deneme yaptın. 15 dakika sonra tekrar dene.')
    expect(toAuthError(new ApiError(429, 'x', undefined, 42), 'login').message).toBe('Çok fazla deneme yaptın. 42 saniye sonra tekrar dene.')
    expect(toAuthError(new ApiError(429, 'x', undefined, 60), 'register').message).toBe('Çok fazla deneme yaptın. 1 dakika sonra tekrar dene.')
    expect(toAuthError(new ApiError(429, 'x'), 'login').message).toBe('Çok fazla deneme yaptın. Biraz sonra tekrar dene.')
  })

  it('treats non-API failures as connectivity problems', () =>
    expect(toAuthError(new TypeError('fetch failed'), 'login').message).toMatch(/Sunucuya ulaşılamadı/))
})

describe('initials', () => {
  it('uses up to two words with Turkish casing', () => {
    expect(initials('mert yılmaz')).toBe('MY')
    expect(initials('  ilkay  ')).toBe('İ')
  })
})

describe('loginRedirectFor (protected-route guard)', () => {
  it('sends someone who just signed out straight to /login, never carrying the page they left', () => {
    for (const page of ['/profile', '/library/watched?x=1', '/settings', '/lists/abc'])
      expect(loginRedirectFor({ status: 'anonymous', reason: 'signed-out' }, page)).toBe('/login')
  })

  it('still carries the page for guests and expired sessions', () => {
    expect(loginRedirectFor({ status: 'anonymous' }, '/library/watched')).toBe('/login?returnTo=%2Flibrary%2Fwatched')
    expect(loginRedirectFor({ status: 'anonymous', reason: 'expired' }, '/profile')).toBe('/login?returnTo=%2Fprofile')
  })
})
