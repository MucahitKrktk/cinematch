import { Link } from 'react-router'
import { MatchBadge } from '@/entities/media/ui/MatchBadge'
import { RatingBadge } from '@/entities/media/ui/RatingBadge'
import { WatchlistToggle } from '@/features/library/ui/WatchlistToggle'
import { routes } from '@/shared/config/routes'
import { Artwork } from '@/shared/ui/Artwork'
import type { TrendItem } from '../api/trendsApi'
import { trendMeta } from '../model/trends'

/**
 * Ranked row (4th place on): serif rank, 16:9 thumbnail, title, meta, TMDB rating and match. The whole row opens
 * the detail page (stretched title link); the watchlist "+" sits on the artwork, outside the link.
 */
export function TrendRow({ item, onWatchlistChange }: { item: TrendItem; onWatchlistChange: (mediaId: string, inWatchlist: boolean) => void }) {
  const { media, rank } = item

  return (
    <div className="group relative flex items-center gap-3 rounded-card border border-line bg-surface/60 p-2.5 transition-[background-color,border-color] duration-(--motion-base) ease-standard hover:border-line-strong hover:bg-surface-raised/70 sm:gap-4">
      <span aria-hidden className="w-8 shrink-0 text-right font-display text-[1.75rem] leading-none font-medium tracking-tight text-fg-subtle italic sm:w-10 sm:text-[2.1rem]">
        {rank}
      </span>
      <span className="relative aspect-video w-28 shrink-0 overflow-hidden rounded-[8px] bg-surface sm:w-40">
        <Artwork
          src={media.backdropSmallUrl ?? media.posterSmallUrl}
          alt=""
          className="absolute inset-0 size-full transition-transform duration-(--motion-poster) ease-standard group-hover:scale-[1.04]"
        />
        <WatchlistToggle
          mediaId={media.id}
          title={media.title}
          inWatchlist={item.inWatchlist}
          source="Trends"
          onChange={(inWatchlist) => onWatchlistChange(media.id, inWatchlist)}
          className="absolute top-1.5 right-1.5 z-10 size-7"
        />
      </span>
      <span className="min-w-0 flex-1">
        <Link
          to={routes.movie(media.id)}
          aria-label={`${rank}. sıra: ${media.title}`}
          className="block truncate text-[15px] font-medium text-fg after:absolute after:inset-0 after:rounded-card after:content-['']"
        >
          {media.title}
        </Link>
        <span className="mt-0.5 block truncate text-[12.5px] text-fg-subtle">{trendMeta(media)}</span>
        <span className="mt-2 flex items-center gap-2.5">
          {media.rating && <span className="[&>span]:text-fg"><RatingBadge rating={media.rating} /></span>}
          {item.matchPercent != null && <MatchBadge percent={item.matchPercent} surface />}
        </span>
      </span>
    </div>
  )
}
