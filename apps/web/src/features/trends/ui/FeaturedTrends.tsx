import { Link } from 'react-router'
import { MatchBadge } from '@/entities/media/ui/MatchBadge'
import { RatingBadge } from '@/entities/media/ui/RatingBadge'
import { WatchlistToggle } from '@/features/library/ui/WatchlistToggle'
import { cn } from '@/shared/lib/cn'
import { routes } from '@/shared/config/routes'
import { Artwork } from '@/shared/ui/Artwork'
import type { TrendItem } from '../api/trendsApi'
import { trendMeta, type TrendWindowKey } from '../model/trends'

interface FeaturedTrendsProps {
  items: readonly TrendItem[]
  window: TrendWindowKey
  onWatchlistChange: (mediaId: string, inWatchlist: boolean) => void
}

/** Ranks 1–3 as an editorial spread: the leader large on the left, two and three stacked beside it. */
export function FeaturedTrends({ items, window, onWatchlistChange }: FeaturedTrendsProps) {
  if (items.length === 0) return null

  return (
    <ol className="grid grid-cols-2 gap-3 sm:gap-3.5 lg:grid-cols-[minmax(0,1.65fr)_minmax(0,1fr)] lg:grid-rows-2">
      {items.map((item, i) => (
        <li
          key={item.media.id}
          className={cn('animate-rise-in', i === 0 ? 'col-span-2 lg:col-span-1 lg:row-span-2' : 'col-span-1')}
          style={{ animationDelay: `calc(var(--motion-slow) * ${0.15 * i})` }}
        >
          <FeaturedCard item={item} lead={i === 0} window={window} onWatchlistChange={onWatchlistChange} />
        </li>
      ))}
    </ol>
  )
}

function FeaturedCard({ item, lead, window, onWatchlistChange }: {
  item: TrendItem
  lead: boolean
  window: TrendWindowKey
  onWatchlistChange: (mediaId: string, inWatchlist: boolean) => void
}) {
  const { media, rank } = item
  const artwork = lead ? (media.backdropUrl ?? media.backdropSmallUrl ?? media.posterUrl) : (media.backdropSmallUrl ?? media.posterSmallUrl)

  return (
    <div className="group relative h-full">
      <Link
        to={routes.movie(media.id)}
        aria-label={`${rank}. sıra: ${media.title}`}
        className={cn(
          'relative flex h-full flex-col justify-end overflow-hidden rounded-card border border-line-strong bg-surface shadow-card',
          'transition-[border-color,box-shadow] duration-(--motion-base) ease-standard hover:border-white/25 hover:shadow-lift',
          lead ? 'aspect-[16/11] sm:aspect-[16/9] lg:aspect-auto lg:min-h-[31rem]' : 'aspect-[4/5] sm:aspect-[16/10] lg:aspect-auto lg:min-h-[15rem]',
        )}
      >
        <Artwork
          src={artwork}
          alt=""
          loading="eager"
          className="absolute inset-0 size-full object-[center_28%] transition-[opacity,transform] duration-(--motion-poster) ease-standard group-hover:scale-[1.03]"
        />
        <div
          aria-hidden
          className={cn(
            'absolute inset-0',
            lead
              ? // Narrow screens have no side scrim, so the text column needs a deeper fade from below.
                'bg-[linear-gradient(180deg,rgb(8_9_11/0.3)_0%,transparent_18%,rgb(8_9_11/0.66)_42%,rgb(8_9_11/0.96)_100%)] sm:bg-[linear-gradient(180deg,rgb(8_9_11/0.3)_0%,transparent_28%,rgb(8_9_11/0.55)_58%,rgb(8_9_11/0.95)_100%)]'
              : 'bg-[linear-gradient(180deg,rgb(8_9_11/0.3)_0%,transparent_22%,rgb(8_9_11/0.62)_48%,rgb(8_9_11/0.96)_100%)]',
          )}
        />
        {lead && <div aria-hidden className="absolute inset-0 hidden bg-[linear-gradient(90deg,rgb(8_9_11/0.7)_0%,transparent_60%)] sm:block" />}

        <div className={cn('relative flex items-end', lead ? 'gap-4 p-5 sm:gap-6 sm:p-7' : 'gap-3 p-3.5 sm:gap-4 sm:p-5')}>
          <span
            aria-hidden
            className={cn(
              'shrink-0 font-display leading-[0.78] font-medium tracking-tight text-media-fg/90 italic',
              lead ? 'text-[clamp(4.6rem,9vw,8rem)]' : 'text-[clamp(3rem,6vw,4.6rem)]',
            )}
          >
            {rank}
          </span>
          <span className="min-w-0 pb-0.5">
            {lead && (
              <span className="block text-eyebrow font-medium text-media-muted uppercase">
                {window === 'day' ? 'Günün' : 'Haftanın'} bir numarası
              </span>
            )}
            <span
              className={cn(
                'block font-display font-semibold text-media-fg',
                lead ? 'mt-2 line-clamp-2 text-[clamp(1.9rem,3.3vw,3rem)] leading-[1.02]' : 'line-clamp-2 text-[1.25rem] leading-[1.08] sm:text-[1.55rem]',
              )}
            >
              {media.title}
            </span>
            <span className={cn('block truncate text-media-muted', lead ? 'mt-2 text-[14px]' : 'mt-1 text-[12.5px] max-sm:hidden')}>
              {trendMeta(media)}
            </span>
            {lead && media.tagline && (
              <span className="mt-2 hidden max-w-xl truncate font-display text-[1.15rem] text-media-emphasis italic md:block">{media.tagline}</span>
            )}
            <span className={cn('flex flex-wrap items-center gap-2.5', lead ? 'mt-3.5' : 'mt-2')}>
              {media.rating && <RatingBadge rating={media.rating} />}
              {item.matchPercent != null && <MatchBadge percent={item.matchPercent} />}
            </span>
          </span>
        </div>
      </Link>
      <div className={cn('absolute', lead ? 'top-4 right-4' : 'top-3 right-3')}>
        <WatchlistToggle
          mediaId={media.id}
          title={media.title}
          inWatchlist={item.inWatchlist}
          source="Trends"
          onChange={(inWatchlist) => onWatchlistChange(media.id, inWatchlist)}
        />
      </div>
    </div>
  )
}
