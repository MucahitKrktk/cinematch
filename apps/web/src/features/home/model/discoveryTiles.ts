import { routes } from '@/shared/config/routes'
import type { DiscoveryCollection } from '../api/homeFeed'

/** Client-side labels for the collection keys returned by the API. Unknown keys are ignored. */
const collectionLabels: Record<string, string> = {
  'top-rated': 'En İyi Filmler',
  'hidden-gems': 'Gizli Cevherler',
  'by-genre': 'Türe Göre',
  'by-mood': 'Ruh Haline Göre',
  'by-runtime': 'Süreye Göre',
  new: 'Yeni Çıkanlar',
}

/** Real Discover destinations: presets where the backend has one, otherwise the matching filter panel opens. */
const tileTarget: Record<string, string> = {
  'top-rated': routes.discoverBy({ collection: 'top-rated' }),
  'hidden-gems': routes.discoverBy({ collection: 'hidden-gems' }),
  new: routes.discoverBy({ collection: 'new' }),
  'by-genre': `${routes.discover}?panel=genre`,
  'by-mood': `${routes.discover}?panel=mood`,
  'by-runtime': `${routes.discover}?panel=runtime`,
}

export interface DiscoveryTile {
  key: string
  label: string
  imageUrl: string | null
  to: string
}

export function toDiscoveryTiles(collections: readonly DiscoveryCollection[]): DiscoveryTile[] {
  return collections.flatMap(({ key, imageUrl }) => {
    const label = collectionLabels[key]
    return label ? [{ key, label, imageUrl, to: tileTarget[key] ?? routes.discover }] : []
  })
}
