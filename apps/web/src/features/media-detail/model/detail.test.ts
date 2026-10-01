import { describe, expect, it } from 'vitest'
import type { Credit } from '../api/mediaDetailApi'
import { countryNames, creditCaption, externalLinks, languageName, makers, releaseDateLabel, shareDescription, statusLabel } from './format'
import { actionFor, applyPatches, optimisticPatch, type UserState } from '@/features/interactions/model/interactionState'

const idle: UserState = { isWatched: false, inWatchlist: false, isFavorite: false, reaction: 'None' }

describe('interaction controls', () => {
  it('toggle based on the current state', () => {
    expect(actionFor('watchlist', idle)).toBe('WatchlistAdd')
    expect(actionFor('watchlist', { ...idle, inWatchlist: true })).toBe('WatchlistRemove')
    expect(actionFor('like', { ...idle, reaction: 'Like' })).toBe('ClearReaction')
    expect(actionFor('dislike', { ...idle, reaction: 'Like' })).toBe('Dislike')
    expect(actionFor('favorite', idle)).toBe('Favorite')
    expect(actionFor('watched', { ...idle, isWatched: true })).toBe('Unwatched')
  })

  it('stack quick successive clicks in order', () => {
    const state = applyPatches(idle, [
      { id: 1, control: 'watchlist', patch: optimisticPatch('WatchlistAdd') },
      { id: 2, control: 'like', patch: optimisticPatch('Like') },
      { id: 3, control: 'like', patch: optimisticPatch('ClearReaction') },
    ])
    expect(state).toEqual({ ...idle, inWatchlist: true, reaction: 'None' })
  })

  it('patch only the directly affected field (server resolves derived rules)', () => {
    expect(optimisticPatch('Watched')).toEqual({ isWatched: true })
    expect(optimisticPatch('Favorite')).toEqual({ isFavorite: true })
    expect(optimisticPatch('ClearReaction')).toEqual({ reaction: 'None' })
    expect(optimisticPatch('Skip')).toEqual({})
  })
})

describe('detail formatting', () => {
  const credit = (role: Credit['role'], character: string | null = null): Credit => ({
    personId: '00000000-0000-4000-8000-000000000001', name: 'X', role, character, profileUrl: null,
  })

  it('localises countries, languages, statuses and dates', () => {
    expect(countryNames(['us', 'GB'])).toEqual(['Amerika Birleşik Devletleri', 'Birleşik Krallık'])
    expect(languageName('en')).toBe('İngilizce')
    expect(statusLabel('Returning Series')).toBe('Devam ediyor')
    expect(statusLabel('Something New')).toBe('Something New')
    expect(releaseDateLabel('2014-11-05')).toBe('5 Kasım 2014')
    expect(releaseDateLabel(null)).toBeNull()
  })

  it('describes credits and picks makers', () => {
    expect(creditCaption(credit('Cast', 'Cooper'))).toBe('Cooper')
    expect(creditCaption(credit('Cast'))).toBe('Oyuncu')
    expect(creditCaption(credit('Director'))).toBe('Yönetmen')
    expect(makers([credit('Cast'), credit('Director'), credit('Creator')])).toHaveLength(2)
  })

  it('builds only known external links', () => {
    expect(
      externalLinks([
        { provider: 'tmdb', externalId: 'tv:106379' },
        { provider: 'imdb', externalId: 'tt0816692' },
        { provider: 'development', externalId: 'x' },
      ]),
    ).toEqual([
      { label: 'TMDB', href: 'https://www.themoviedb.org/tv/106379' },
      { label: 'IMDb', href: 'https://www.imdb.com/title/tt0816692/' },
    ])
  })

  it('shortens share descriptions', () => {
    expect(shareDescription('a '.repeat(200), 'x', 20)).toHaveLength(20)
    expect(shareDescription(null, 'Yedek')).toBe('Yedek')
  })
})
