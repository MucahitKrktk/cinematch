import { MatchCard } from '@/entities/media/ui/MatchCard'
import { WatchlistToggle } from '@/features/library/ui/WatchlistToggle'
import type { RecommendedMedia } from '../api/homeFeed'

export function RecommendationCard({ item, inWatchlist, personal }: { item: RecommendedMedia; inWatchlist: boolean; personal: boolean }) {
  return (
    <MatchCard
      media={item.media}
      matchPercent={personal ? item.matchPercent : undefined}
      action={<WatchlistToggle mediaId={item.media.id} title={item.media.title} inWatchlist={inWatchlist} />}
    />
  )
}
