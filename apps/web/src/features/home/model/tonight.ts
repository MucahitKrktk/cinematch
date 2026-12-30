import { reasonText } from '@/entities/recommendation/reasonText'
import type { HomePick } from '../api/homeFeed'

/** Why this one, in a few words; without a reason the genres speak. */
export function tonightReason({ source, reason, media }: HomePick): string {
  switch (source) {
    case 'Watchlist':
      return 'Listende seni bekliyor'
    case 'Taste':
      return 'Bana göre dediklerinden, daha izlemedin'
    case 'Recommendation':
      return reason ? reasonText(reason, 'High') : media.genres.slice(0, 2).join(', ')
  }
}

interface Shown {
  media: { id: string }
}

/** The pick to show: the held one (with its fresh state, or as it was if the feed moved on), else the first. */
export function currentPick<T extends Shown>(featured: readonly T[], held: T | null): T | undefined {
  return held ? (featured.find((p) => p.media.id === held.media.id) ?? held) : featured[0]
}

/** The neighbour of the shown pick, round and round. */
export function stepPick<T extends Shown>(featured: readonly T[], shown: T, by: 1 | -1): T {
  const at = featured.findIndex((p) => p.media.id === shown.media.id)
  return featured[(at + by + featured.length) % featured.length] ?? shown
}
