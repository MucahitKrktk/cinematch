import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { Artwork } from '@/shared/ui/Artwork'
import type { RankedMedia } from '../api/homeFeed'

export function TrendingCard({ item }: { item: RankedMedia }) {
  const { media, rank } = item

  return (
    <div role="listitem" className="snap-start">
      <Link
        to={routes.movie(media.id)}
        className="group relative block aspect-[1.37] overflow-hidden rounded-card border border-line bg-surface transition-[border-color] duration-(--motion-base) ease-standard hover:border-white/25"
      >
        <Artwork
          src={media.backdropSmallUrl ?? media.posterSmallUrl}
          alt=""
          className="absolute inset-0 size-full transition-[opacity,transform] duration-(--motion-poster) ease-standard group-hover:scale-[1.05]"
        />
        <div className="absolute inset-0 bg-[linear-gradient(180deg,transparent_40%,rgb(8_9_11/0.88)_100%)]" />
        <div className="absolute inset-x-0 bottom-0 flex items-end gap-2.5 p-3">
          <span aria-label={`${rank}. sıra`} className="text-[2.35rem] leading-[0.78] font-semibold text-media-fg tabular-nums">
            {rank}
          </span>
          <span className="min-w-0">
            <span className="block truncate text-[13px] font-medium text-media-fg">{media.title}</span>
            {media.year && <span className="block text-[12px] text-media-muted">{media.year}</span>}
          </span>
        </div>
      </Link>
    </div>
  )
}
