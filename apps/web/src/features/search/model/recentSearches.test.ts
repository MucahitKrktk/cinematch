import { beforeEach, describe, expect, it, vi } from 'vitest'
import { addRecentSearch, readRecentSearches, removeRecentSearch } from './recentSearches'

beforeEach(() => {
  const store = new Map<string, string>()
  vi.stubGlobal('localStorage', {
    getItem: (k: string) => store.get(k) ?? null,
    setItem: (k: string, v: string) => void store.set(k, v),
  })
})

describe('recent searches', () => {
  it('keeps the newest first, deduplicates case-insensitively and caps the list', () => {
    for (const q of ['dune', 'nolan', 'DUNE', 'a', ...'bcdefghij'.split('').map((c) => `${c}${c}`)]) addRecentSearch('u1', q)
    const recent = readRecentSearches('u1')
    expect(recent).toHaveLength(8)
    expect(recent[0]).toBe('jj')
    expect(recent.filter((q) => q.toLowerCase() === 'dune')).toHaveLength(0) // pushed out by newer ones
  })

  it('is separate per viewer and supports removal', () => {
    addRecentSearch('u1', 'Yıldızlararası')
    addRecentSearch('anon', 'dark')
    expect(readRecentSearches('u1')).toEqual(['Yıldızlararası'])
    expect(removeRecentSearch('u1', 'Yıldızlararası')).toEqual([])
    expect(readRecentSearches('anon')).toEqual(['dark'])
  })
})
