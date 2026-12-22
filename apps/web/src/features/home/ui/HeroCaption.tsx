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
    <div className="flex items-center justify-between gap-4 md:flex-col md:items-end md:justify-start md:gap-0 md:text-right">
      <div key={active.id} className="animate-fade-in" aria-live="polite">
        {active.tagline && (
          <p className="hidden max-w-[20rem] font-display md:block text-[1.16rem] leading-[1.15] font-semibold text-media-fg">
            “{active.tagline}”
          </p>
        )}
        <Link
          to={routes.media(active)}
          className="inline-block md:mt-2 rounded text-[13px] text-media-muted transition-colors duration-(--motion-fast) hover:text-media-fg"
        >
          {active.title}
        </Link>
      </div>

      {items.length > 1 && (
        <div className="flex shrink-0 items-center gap-1 md:mt-4"
          role="group"
          aria-label="Öne çıkanlar"
          onKeyDown={(event) => {
            if (event.key === 'ArrowRight') onSelect((activeIndex + 1) % items.length)
            if (event.key === 'ArrowLeft') onSelect((activeIndex - 1 + items.length) % items.length)
          }}
        >
          {items.map((media, i) => (
            <button
              key={media.id}
              type="button"
              onClick={() => onSelect(i)}
              aria-label={`${i + 1}. öne çıkan: ${media.title}`}
              aria-current={i === activeIndex}
              className="group py-3"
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
