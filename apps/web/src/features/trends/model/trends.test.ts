import { afterEach, describe, expect, it, vi } from 'vitest'
import type { TrendItem } from '../api/trendsApi'
import { parseChoices, splitFeatured, toApiQuery, toSearchParams, trendMeta, updatedAgo, withChoice } from './trends'

const media = (overrides: Partial<TrendItem['media']> = {}): TrendItem['media'] => ({
  id: '00000000-0000-4000-8000-000000000001',
  type: 'Movie',
  title: 'Dune',
  year: 2024,
  runtimeMinutes: 166,
  posterUrl: null,
  posterSmallUrl: null,
  backdropUrl: null,
  backdropSmallUrl: null,
  tagline: null,
  genres: ['Bilim Kurgu', 'Macera', 'Dram'],
  rating: null,
  ...overrides,
})
const item = (rank: number): TrendItem => ({ rank, media: media(), providerScore: 100 - rank, matchPercent: null, inWatchlist: false })

describe('trend choices', () => {
  it('reads the URL leniently and defaults to this week, everything', () => {
    expect(parseChoices(new URLSearchParams('window=day&type=tv'))).toEqual({ window: 'day', type: 'tv' })
    expect(parseChoices(new URLSearchParams('window=month&type=person'))).toEqual({ window: 'week', type: 'all' })
  })

  it('keeps defaults out of the URL', () => {
    expect(toSearchParams({ window: 'week', type: 'all' }).toString()).toBe('')
    expect(toSearchParams({ window: 'day', type: 'movie' }).toString()).toBe('window=day&type=movie')
  })

  it('maps to the API contract', () => {
    expect(toApiQuery({ window: 'day', type: 'tv' })).toEqual({ window: 'Day', type: 'TvShow' })
    expect(toApiQuery({ window: 'week', type: 'all' })).toEqual({ window: 'Week', type: 'All' })
  })
})

describe('quick successive choices', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('keeps the first tap when the second comes before the page re-renders', () => {
    const location = { search: '' }
    vi.stubGlobal('location', location)

    location.search = '?' + withChoice({ window: 'day' }).toString()
    expect(withChoice({ type: 'tv' }).toString()).toBe('window=day&type=tv')
  })
})

describe('trend presentation', () => {
  it('features the first three ranks and continues with the rest', () => {
    const { featured, rest } = splitFeatured([1, 2, 3, 4, 5].map(item))
    expect(featured.map((i) => i.rank)).toEqual([1, 2, 3])
    expect(rest.map((i) => i.rank)).toEqual([4, 5])
  })

  it('writes year, kind and two genres', () => {
    expect(trendMeta(media())).toBe('2024 · Film · Bilim Kurgu · Macera')
    expect(trendMeta(media({ type: 'TvShow', year: null, genres: [] }))).toBe('Dizi')
  })

  it('says how fresh the list is', () => {
    const now = Date.parse('2026-09-24T12:00:00Z')
    expect(updatedAgo('2026-09-24T11:59:40Z', now)).toBe('az önce')
    expect(updatedAgo('2026-09-24T11:25:00Z', now)).toBe('35 dakika önce')
    expect(updatedAgo('2026-09-24T09:00:00Z', now)).toBe('3 saat önce')
    expect(updatedAgo('2026-09-23T10:00:00Z', now)).toBe('dün')
  })
})
