import { Link } from 'react-router'
import type { MediaSummary } from '@/entities/media/model'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'

interface HeroCaptionProps {
  items: readonly MediaSummary[]
  activeIndex: number
  onSelect: (index: number) => void
}

/** Editorial tagline of the featured title plus carousel indicators. */
export function HeroCaption({ items, activeIndex, onSelect }: HeroCaptionProps) {
  const active = items[activeIndex]
  if (!active) return null

  return (
    <div className="flex flex-col items-end text-right">
      <div key={active.id} className="animate-fade-in" aria-live="polite">
        {active.tagline && (
          <p className="max-w-[20rem] font-display text-[1.45rem] leading-[1.15] font-medium text-media-fg italic">
            “{active.tagline}”
          </p>
        )}
        <Link
          to={routes.movie(active.id)}
          className="mt-2 inline-block rounded text-[13px] text-media-muted transition-colors duration-(--motion-fast) hover:text-media-fg"
        >
          {active.title}
        </Link>
      </div>

      {items.length > 1 && (
        <div className="mt-4 flex items-center gap-1" role="group" aria-label="Öne çıkanlar">
          {items.map((media, i) => (
            <button
              key={media.id}
              type="button"
              onClick={() => onSelect(i)}
              aria-label={`${i + 1}. öne çıkan: ${media.title}`}
              aria-current={i === activeIndex}
              className="group py-2"
            >
              <span
                className={cn(
                  'block h-[3px] rounded-full transition-[width,background-color] duration-(--motion-slow) ease-emphasized',
                  i === activeIndex ? 'w-9 bg-cream' : 'w-5 bg-white/25 group-hover:bg-white/50',
                )}
              />
            </button>
          ))}
        </div>
      )}
    </div>
  )
}
