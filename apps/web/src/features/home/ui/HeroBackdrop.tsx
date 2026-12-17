import { useState } from 'react'
import type { MediaSummary } from '@/entities/media/model'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'

interface HeroBackdropProps {
  items: readonly MediaSummary[]
  activeIndex: number
}

/** Stacked backdrops cross-faded by opacity; scrims keep copy legible in both themes. */
export function HeroBackdrop({ items, activeIndex }: HeroBackdropProps) {
  // Stacked layers all sit in the viewport, so loading="lazy" would still fetch every backdrop up front (~700 KB
  // measured on the real catalog). Load what has been shown plus the next one, so the crossfade stays preloaded.
  const [shownUpTo, setShownUpTo] = useState(activeIndex)
  if (activeIndex > shownUpTo) setShownUpTo(activeIndex)

  return (
    <div aria-hidden className="film-grain absolute inset-0 -z-10 overflow-hidden bg-media-scrim">
      {items.map((media, i) => (
        <div
          key={media.id}
          className={cn(
            'absolute inset-0 transition-opacity duration-(--motion-crossfade) ease-standard',
            i === activeIndex ? 'opacity-100' : 'opacity-0',
          )}
        >
          {(i <= shownUpTo + 1 || i === activeIndex) && (
            <Artwork
              src={media.backdropUrl}
              alt=""
              loading={i === 0 ? 'eager' : 'lazy'}
              fetchPriority={i === 0 ? 'high' : 'low'}
              className="size-full object-[center_28%]"
            />
          )}
        </div>
      ))}
      <div className="absolute inset-0 bg-media-scrim/45 md:hidden" />
      <div className="absolute inset-0 bg-[linear-gradient(90deg,rgb(8_9_11/0.92)_0%,rgb(8_9_11/0.72)_26%,rgb(8_9_11/0.2)_58%,transparent_78%)]" />
      <div className="absolute inset-x-0 top-0 h-40 bg-[linear-gradient(180deg,rgb(8_9_11/0.6),transparent)]" />
      {/* Dark theme dissolves into the canvas; light theme keeps the hero a dark cinematic band so copy stays legible. */}
      <div className="absolute inset-x-0 bottom-0 h-44 bg-[linear-gradient(0deg,var(--canvas),transparent)] light:bg-[linear-gradient(0deg,rgb(8_9_11/0.85),transparent)]" />
    </div>
  )
}
