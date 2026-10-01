import type { MediaSummary } from '@/entities/media/model'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'

/** Dimmed artwork of the current card, cross-faded as the deck advances. */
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
          <Artwork src={media.backdropUrl} alt="" className="size-full scale-105 object-[center_25%] opacity-35 blur-[2px] light:opacity-20" />
        </div>
      ))}
      <div className="absolute inset-0 bg-[radial-gradient(60%_55%_at_62%_30%,color-mix(in_oklab,var(--ambient)_50%,transparent),transparent_75%)] opacity-80 light:opacity-30" />
      <div className="absolute inset-0 bg-[linear-gradient(90deg,var(--canvas)_0%,color-mix(in_oklab,var(--canvas)_70%,transparent)_30%,transparent_60%,color-mix(in_oklab,var(--canvas)_55%,transparent)_100%)]" />
      <div className="absolute inset-x-0 bottom-0 h-1/2 bg-[linear-gradient(0deg,var(--canvas),transparent)]" />
      <div className="absolute inset-x-0 top-0 h-40 bg-[linear-gradient(180deg,rgb(8_9_11/0.5),transparent)] light:hidden" />
    </div>
  )
}
