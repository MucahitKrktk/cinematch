import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { Artwork } from '@/shared/ui/Artwork'
import type { MediaSummary } from '../model'
import { MatchBadge } from './MatchBadge'
import { RatingBadge } from './RatingBadge'

/** Poster grid card (Discover, Search): artwork first, only the essentials underneath. */
export function PosterCard({ media, matchPercent }: { media: MediaSummary; matchPercent?: number | null }) {
  return (
    <Link to={routes.media(media)} className="group block rounded-card">
      <div className="relative aspect-[2/3] overflow-hidden rounded-card bg-surface shadow-card transition-[box-shadow] duration-(--motion-base) ease-standard after:absolute after:inset-0 after:rounded-[inherit] after:shadow-[inset_0_0_0_1px_rgb(255_255_255/0.12)] group-hover:shadow-lift">
        <Artwork
          src={media.posterSmallUrl ?? media.backdropSmallUrl}
          alt=""
          className="absolute inset-0 size-full transition-[opacity,transform] duration-(--motion-poster) ease-standard group-hover:scale-[1.03]"
        />
        {matchPercent != null && (
          <span className="absolute top-2 left-2">
            <MatchBadge percent={matchPercent} />
          </span>
        )}
        {media.rating && (
          <span className="absolute right-2 bottom-2 rounded-md bg-media-scrim/70 px-1.5 py-1 leading-none backdrop-blur-md">
            <RatingBadge rating={media.rating} />
          </span>
        )}
      </div>
      <p className="mt-2.5 truncate text-[14px] font-medium text-fg">{media.title}</p>
      <p className="text-[12.5px] text-fg-subtle">
        {[media.year, media.type === 'TvShow' ? 'Dizi' : 'Film'].filter(Boolean).join(' · ')}
      </p>
    </Link>
  )
}
