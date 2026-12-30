import { describe, expect, it } from 'vitest'
import type { HomePick } from '../api/homeFeed'
import { currentPick, stepPick, tonightReason } from './tonight'

const pick = (id: string, source: HomePick['source'] = 'Recommendation'): HomePick => ({
  media: { id, type: 'Movie', title: id, year: 2020, runtimeMinutes: 100, posterUrl: null, posterSmallUrl: null, backdropUrl: null, backdropSmallUrl: null, tagline: null, genres: ['Dram', 'Suç', 'Gizem'], rating: null },
  matchPercent: 80,
  source,
  reason: { kind: 'Popular', genres: [], similarTitle: null },
})

describe('tonight pick', () => {
  it('says where it comes from; without a reason it names the genres', () => {
    expect(tonightReason(pick('a', 'Watchlist'))).toBe('Listende seni bekliyor')
    expect(tonightReason(pick('a', 'Taste'))).toBe('Bana göre dediklerinden, daha izlemedin')
    expect(tonightReason(pick('a'))).toBe('Bu aralar çok konuşuluyor.')
    expect(tonightReason({ ...pick('a'), reason: null })).toBe('Dram, Suç')
  })

  it('steps round in both directions', () => {
    const all = [pick('a'), pick('b'), pick('c')]
    expect(stepPick(all, pick('a'), -1).media.id).toBe('c')
    expect(stepPick(all, pick('c'), 1).media.id).toBe('a')
  })

  it('stays with the shown title when the feed is refreshed around it', () => {
    const held = pick('b')
    expect(currentPick([pick('a'), pick('b', 'Watchlist')], held)?.source).toBe('Watchlist')
    expect(currentPick([pick('a')], held)).toBe(held)
    expect(currentPick([pick('a')], null)?.media.id).toBe('a')
  })
})
