import { Star } from 'lucide-react'
import { formatRating } from '../format'
import type { MediaRating } from '../model'

export function RatingBadge({ rating }: { rating: MediaRating }) {
  return (
    <span
      className="inline-flex items-center gap-1 text-[13px] font-medium text-media-fg tabular-nums"
      title={`${rating.source} puanı`}
    >
      <Star aria-hidden className="size-3.5 fill-star text-star" />
      <span className="sr-only">{rating.source} puanı </span>
      {formatRating(rating.value)}
    </span>
  )
}
