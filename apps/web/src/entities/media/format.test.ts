import { describe, expect, it } from 'vitest'
import { formatGenres, formatMatch, formatMediaMeta, formatRating, formatRuntime } from './format'

describe('formatRuntime', () => {
  it.each([
    [169, '2s 49dk'],
    [120, '2s'],
    [45, '45dk'],
    [0, null],
    [null, null],
  ])('%s → %s', (input, expected) => expect(formatRuntime(input)).toBe(expected))
})

describe('formatMediaMeta', () => {
  it('joins year and runtime for movies', () =>
    expect(formatMediaMeta({ year: 2014, runtimeMinutes: 169, type: 'Movie' })).toBe('2014 · 2s 49dk'))

  it('labels TV shows instead of runtime', () =>
    expect(formatMediaMeta({ year: 2024, runtimeMinutes: null, type: 'TvShow' })).toBe('2024 · Dizi'))

  it('skips missing parts', () =>
    expect(formatMediaMeta({ year: null, runtimeMinutes: 90, type: 'Movie' })).toBe('1s 30dk'))
})

describe('misc formatters', () => {
  it('formats rating with one decimal', () => expect(formatRating(8)).toBe('8.0'))
  it('limits genres', () => expect(formatGenres(['A', 'B', 'C', 'D'])).toBe('A · B · C'))
  it('formats match percent', () => expect(formatMatch(95.6)).toBe('%96 eşleşme'))
})
