import { describe, expect, it } from 'vitest'
import { swipeBatchPath, swipeQueryKeys } from '../api/swipeApi'
import { apiType, DEFAULT_SWIPE_TYPE, swipeTypeOptions } from './type'

describe('Swipe content-type filter', () => {
  it('offers Karışık | Film | Dizi, with the mix as the default', () => {
    expect(swipeTypeOptions.map((o) => o.label)).toEqual(['Karışık', 'Film', 'Dizi'])
    expect(swipeTypeOptions.map((o) => o.value)).toEqual(['all', 'movie', 'tv'])
    expect(DEFAULT_SWIPE_TYPE).toBe('all')
  })

  it('maps the choice to the API: the mix sends no type at all (the request is what it always was)', () => {
    expect(apiType('all')).toBeUndefined()
    expect(apiType('movie')).toBe('Movie')
    expect(apiType('tv')).toBe('TvShow')
    expect(swipeBatchPath(10, [])).toBe('/swipe?limit=10')
    expect(swipeBatchPath(10, [], 'all')).toBe('/swipe?limit=10')
    expect(swipeBatchPath(10, [], 'movie')).toBe('/swipe?limit=10&type=Movie')
    expect(swipeBatchPath(10, [], 'tv')).toBe('/swipe?limit=10&type=TvShow')
  })

  it('keeps the exclusion list (duplicate protection) in a filtered request', () => {
    const a = '00000000-0000-4000-8000-000000000001'
    const b = '00000000-0000-4000-8000-000000000002'
    expect(swipeBatchPath(10, [a, b], 'tv')).toBe(`/swipe?limit=10&exclude=${a}&exclude=${b}&type=TvShow`)
  })

  it('gives every type its own feed: switching starts clean, switching back never reuses a stale deck', () => {
    const key = (type?: 'all' | 'movie' | 'tv') => JSON.stringify(swipeQueryKeys.candidates('u1', 's1', 0, type))
    expect(new Set([key('all'), key('movie'), key('tv')]).size).toBe(3)
    expect(key()).toBe(key('all')) // no type = the mix
    expect(JSON.stringify(swipeQueryKeys.candidates('u2', 's1', 0, 'movie'))).not.toBe(key('movie')) // per viewer, as before
    expect(JSON.stringify(swipeQueryKeys.candidates('u1', 's1', 1, 'movie'))).not.toBe(key('movie')) // "Önerilerimi yenile" still refreshes
  })
})
