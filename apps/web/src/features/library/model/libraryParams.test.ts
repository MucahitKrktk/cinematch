import { describe, expect, it } from 'vitest'
import { addedLabel, belongsToView, parseLibraryFilters, toLibraryApiQuery, toLibrarySearchParams } from './libraryParams'

describe('library params', () => {
  it('round-trips valid filters and drops invalid ones', () => {
    const filters = parseLibraryFilters(new URLSearchParams('type=tv&genre=drama&decade=2010&q=dark&sort=title'))
    expect(toLibrarySearchParams(filters).toString()).toBe('q=dark&type=tv&genre=drama&decade=2010&sort=title')
    expect(parseLibraryFilters(new URLSearchParams('type=anime&genre=BAD!&decade=1800&sort=random'))).toEqual({})
  })

  it('maps to the API including decade ranges', () => {
    expect(toLibraryApiQuery('watchlist', { decade: '2010', sort: 'match' })).toBe('view=Watchlist&pageSize=24&yearFrom=2010&sort=Match')
    expect(toLibraryApiQuery('loved', {})).toBe('view=Loved&pageSize=24')
    expect(toLibraryApiQuery('watched', { decade: 'classic', type: 'movie' })).toBe('view=Watched&pageSize=24&type=Movie&yearTo=1989')
  })

  it('knows when an item left its view', () => {
    const state = { inWatchlist: false, isWatched: true, reaction: 'None' }
    expect(belongsToView('watchlist', state)).toBe(false)
    expect(belongsToView('watched', state)).toBe(true)
    expect(belongsToView('loved', state)).toBe(false)
    expect(belongsToView('loved', { ...state, reaction: 'Like' })).toBe(true)
    // "Bana göre" is about titles not seen yet: once watched, the same mark is a heart in the library.
    expect(belongsToView('taste', { ...state, reaction: 'Like' })).toBe(false)
    expect(belongsToView('taste', { ...state, isWatched: false, reaction: 'Like' })).toBe(true)
  })

  it('formats when a title was added', () => {
    const now = new Date('2026-09-23T12:00:00Z')
    expect(addedLabel('2026-09-23T08:00:00Z', now)).toBe('bugün')
    expect(addedLabel('2026-09-20T08:00:00Z', now)).toBe('3 gün önce')
    expect(addedLabel('2026-05-01T08:00:00Z', now)).toBe('1 Mayıs 2026')
    expect(addedLabel(null, now)).toBeNull()
  })
})
