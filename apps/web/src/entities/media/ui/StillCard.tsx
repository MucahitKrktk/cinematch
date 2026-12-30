import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { Artwork } from '@/shared/ui/Artwork'
import { formatMediaMeta } from '../format'
import type { MediaSummary } from '../model'

interface StillCardProps {
  media: MediaSummary
  /** Omit for guests: without a taste profile the percentage is not personal. */
  matchPercent?: number | undefined
  /** Optional control in the bottom-right corner (kept outside the link). */
  action?: ReactNode
}

/** A still with its name at the top: Home's rows and "Sana benzer öneriler". The whole card opens the title. */
export function StillCard({ media, matchPercent, action }: StillCardProps) {
  return (
    <div role="listitem" data-theme="dark" className="group relative snap-start">
      <Link to={routes.media(media)} className="relative block aspect-[1.28] overflow-hidden rounded-[22px] bg-surface shadow-card">
        <Artwork
          src={media.backdropSmallUrl ?? media.posterSmallUrl}
          alt=""
          className="absolute inset-0 size-full transition-[opacity,transform] duration-(--motion-poster) ease-standard group-hover:scale-[1.04]"
        />
        <div className="absolute inset-0 rounded-[inherit] bg-[linear-gradient(180deg,rgb(8_9_11/0.72)_0%,rgb(8_9_11/0.22)_42%,transparent_64%)] shadow-[inset_0_0_0_1px_rgb(255_255_255/0.14)]" />
        <div className="absolute inset-x-0 top-0 p-4">
          <h3 className="line-clamp-2 text-[17px] leading-tight font-semibold text-media-fg">{media.title}</h3>
          <p className="mt-1 truncate text-[13px] text-media-muted">
            {[formatMediaMeta(media), matchPercent !== undefined && `sana %${matchPercent} uygun`].filter(Boolean).join(' · ')}
          </p>
        </div>
      </Link>
      {action && <div className="absolute right-3 bottom-3">{action}</div>}
    </div>
  )
}
