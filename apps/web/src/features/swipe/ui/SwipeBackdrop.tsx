import type { MediaSummary } from '@/entities/media/model'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'

/** The page's light comes from the card on top; it cross-fades as the deck advances. */
export function SwipeBackdrop({ items, activeId }: { items: readonly MediaSummary[]; activeId: string | undefined }) {
  return (
    <div aria-hidden className="pointer-events-none absolute inset-0 -z-10 overflow-hidden">
      {items.map((media) => (
        <div
          key={media.id}
          className={cn(
            'absolute inset-0 transition-opacity duration-(--motion-crossfade) ease-standard',
            media.id === activeId ? 'opacity-100' : 'opacity-0',
          )}
        >
          <Artwork src={media.backdropUrl} alt="" className="size-full scale-125 opacity-70 blur-[70px] saturate-150" />
        </div>
      ))}
      <div className="absolute inset-0 bg-canvas/35" />
      <div className="absolute inset-x-0 bottom-0 h-1/2 bg-[linear-gradient(0deg,color-mix(in_oklab,var(--canvas)_70%,transparent),transparent)]" />
    </div>
  )
}
