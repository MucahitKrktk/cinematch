import { MatchCard } from '@/entities/media/ui/MatchCard'
import { WatchlistToggle } from '@/features/library/ui/WatchlistToggle'
import type { RecommendedMedia } from '../api/homeFeed'

export function RecommendationCard({ item, inWatchlist }: { item: RecommendedMedia; inWatchlist: boolean }) {
  return (
    <MatchCard
      media={item.media}
      matchPercent={item.matchPercent}
      action={<WatchlistToggle mediaId={item.media.id} title={item.media.title} inWatchlist={inWatchlist} />}
    />
  )
}
