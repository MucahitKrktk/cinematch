import { describe, expect, it } from 'vitest'
import { toDiscoveryTiles } from './discoveryTiles'

describe('toDiscoveryTiles', () => {
  it('labels known collections and drops unknown ones', () => {
    const tiles = toDiscoveryTiles([
      { key: 'hidden-gems', imageUrl: null },
      { key: 'unknown', imageUrl: null },
    ])
    expect(tiles).toEqual([
      { key: 'hidden-gems', label: 'Gizli Cevherler', imageUrl: null, to: '/discover?collection=hidden-gems' },
    ])
  })
})
