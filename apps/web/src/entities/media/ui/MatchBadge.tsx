import { cn } from '@/shared/lib/cn'
import { formatMatch } from '../format'

/** `surface`: placed on the page background rather than artwork, so it takes the theme's ink. */
export function MatchBadge({ percent, surface = false }: { percent: number; surface?: boolean }) {
  return (
    <span
      className={cn(
        'inline-flex items-center rounded-full px-2.5 py-1.5 text-[12px] leading-none font-semibold tabular-nums',
        surface ? 'bg-overlay-active text-fg' : 'bg-media-scrim/60 text-media-fg backdrop-blur-md',
      )}
    >
      {formatMatch(percent)}
    </span>
  )
}
