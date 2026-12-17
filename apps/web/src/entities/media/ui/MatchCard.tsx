import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { Artwork } from '@/shared/ui/Artwork'
import { formatGenres, formatMediaMeta } from '../format'
import type { MediaSummary } from '../model'
import { MatchBadge } from './MatchBadge'
import { RatingBadge } from './RatingBadge'

interface MatchCardProps {
  media: MediaSummary
  /** Omit for guests: without a taste profile the percentage is not personal, so no badge is shown. */
  matchPercent?: number | undefined
  /** Optional control in the top-right corner (kept outside the link). */
  action?: ReactNode
}

/** Backdrop card with match %, used by Home recommendations and "Similar for you". Whole card links to the detail page. */
export function MatchCard({ media, matchPercent, action }: MatchCardProps) {
  return (
    <div role="listitem" className="group relative snap-start">
      <Link
        to={routes.media(media)}
        className="relative block aspect-[1.18] overflow-hidden rounded-card border border-line-strong bg-surface shadow-card transition-[border-color,box-shadow] duration-(--motion-base) ease-standard hover:border-white/25 hover:shadow-lift"
      >
        <Artwork
          src={media.backdropSmallUrl ?? media.posterSmallUrl}
          alt=""
          className="absolute inset-0 size-full transition-[opacity,transform] duration-(--motion-poster) ease-standard group-hover:scale-[1.04]"
        />
        <div className="absolute inset-0 bg-[linear-gradient(180deg,rgb(8_9_11/0.25)_0%,transparent_30%,rgb(8_9_11/0.6)_58%,rgb(8_9_11/0.96)_100%)]" />
        <div className="absolute inset-x-0 bottom-0 p-4">
          <h3 className="truncate text-[16.5px] font-semibold text-media-fg">{media.title}</h3>
          <div className="mt-1 flex items-center justify-between gap-2 text-[13px] text-media-muted">
            <span className="truncate">{formatMediaMeta(media)}</span>
            {media.rating && <RatingBadge rating={media.rating} />}
          </div>
          {media.genres.length > 0 && (
            <p className="mt-2.5 truncate text-[12.5px] text-media-muted">{formatGenres(media.genres)}</p>
          )}
        </div>
      </Link>
      {matchPercent !== undefined && (
        <div className="pointer-events-none absolute top-3 left-3">
          <MatchBadge percent={matchPercent} />
        </div>
      )}
      {action && <div className="absolute top-3 right-3">{action}</div>}
    </div>
  )
}
