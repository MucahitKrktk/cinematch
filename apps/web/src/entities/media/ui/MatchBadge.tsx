import { cn } from '@/shared/lib/cn'
import { formatMatch } from '../format'

/** `surface`: placed on the page background rather than artwork, so the light theme needs darker ink. */
export function MatchBadge({ percent, surface = false }: { percent: number; surface?: boolean }) {
  return (
    <span
      className={cn(
        'inline-flex items-center rounded-md border px-2 py-1 text-[11.5px] leading-none font-medium text-match backdrop-blur-md',
        // On artwork the tint alone disappears over bright stills, so the badge carries its own dark green ground.
        surface ? 'border-match/20 bg-match-bg light:border-[#1f7a4d]/25 light:bg-[#e3f4ea] light:text-[#1f7a4d]' : 'border-match/35 bg-[rgb(13_36_24/0.88)]',
      )}
    >
      {formatMatch(percent)}
    </span>
  )
}
