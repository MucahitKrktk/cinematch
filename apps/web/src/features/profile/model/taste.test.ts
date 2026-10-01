import { describe, expect, it } from 'vitest'
import type { Taste } from '../api/profileApi'
import { dominant, eraHref, runtimeHref, tasteSummary } from './taste'

const base: Taste = {
  stage: 'Forming', signalCount: 10, positiveCount: 9,
  topGenres: [
    { slug: 'science-fiction', name: 'Bilim Kurgu', share: 0.4, affinity: 0.7 },
    { slug: 'thriller', name: 'Gerilim', share: 0.3, affinity: 0.5 },
    { slug: 'drama', name: 'Dram', share: 0.1, affinity: 0.21 },
  ],
  lessPreferred: [],
  eras: [
    { key: 'pre-1980', from: null, to: 1979, share: 0 },
    { key: '2010-2019', from: 2010, to: 2019, share: 0.6 },
    { key: '2020', from: 2020, to: null, share: 0.4 },
  ],
  runtimes: null,
  types: { movie: 0.8, tvShow: 0.2 },
  ratings: null,
  representative: [],
}

describe('taste summary', () => {
  it('is built from real dimensions only', () =>
    expect(tasteSummary(base)).toBe('Bilim kurgu ve gerilim sende öne çıkıyor. Özellikle 2010’ların yapımlarına daha sık yöneliyorsun. Filmlere dizilerden daha çok yöneliyorsun.'))

  it('omits weak or missing dimensions', () =>
    expect(tasteSummary({ ...base, topGenres: [], eras: null, types: { movie: 0.5, tvShow: 0.5 } })).toBe(
      'Zevkin tek bir türe bağlı değil; farklı türlerde tercihlerin dengeli.',
    ))

  it('says nothing for a starting profile', () => expect(tasteSummary({ ...base, stage: 'Starting' })).toBeNull())

  it('finds only a clearly dominant era', () => {
    expect(dominant(base.eras)?.key).toBe('2010-2019')
    expect(dominant([{ key: 'a', from: null, to: null, share: 0.3 }])).toBeUndefined()
  })

  it('links dimensions to Discover filters', () => {
    expect(eraHref({ key: '2020', from: 2020, to: null, share: 1 })).toBe('/discover?yearFrom=2020')
    expect(runtimeHref({ key: 'short', from: null, to: 89, share: 1 })).toBe('/discover?type=movie&runtimeMax=89')
  })
})
