import { useRef, type PointerEvent } from 'react'
import { ChevronRight, Plus } from 'lucide-react'
import { Link } from 'react-router'
import type { MediaSummary } from '@/entities/media/model'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'
import { Skeleton } from '@/shared/ui/Skeleton'
import { ListButton } from './ListButton'
import { roundButton } from './roundButton'

const SWIPE_PX = 48

interface HomeHeroProps {
  items: readonly MediaSummary[]
  media: MediaSummary
  inWatchlist: boolean
  onShow: (media: MediaSummary) => void
}

/** "Bugün öne çıkanlar": the day's most watched films and series, one at a time from edge to edge. Moved by hand only. */
export function HomeHero({ items, media, inWatchlist, onShow }: HomeHeroProps) {
  const at = items.findIndex((m) => m.id === media.id)
  const step = (by: 1 | -1) => {
    const next = items[(at + by + items.length) % items.length]
    if (next && items.length > 1) onShow(next)
  }
  const start = useRef<{ x: number; y: number } | null>(null)

  // Swipe left/right anywhere on the hero; a mouse press on a link or button stays a click.
  const onPointerDown = (event: PointerEvent) => {
    const onControl = event.pointerType === 'mouse' && (event.target as HTMLElement).closest('a, button')
    start.current = onControl || !event.isPrimary ? null : { x: event.clientX, y: event.clientY }
  }
  const onPointerUp = (event: PointerEvent) => {
    const from = start.current
    start.current = null
    if (!from) return
    const dx = event.clientX - from.x
    if (Math.abs(dx) >= SWIPE_PX && Math.abs(dx) > Math.abs(event.clientY - from.y)) step(dx < 0 ? 1 : -1)
  }

  return (
    <section
      data-theme="dark"
      aria-labelledby="home-hero-title"
      onPointerDown={onPointerDown}
      onPointerUp={onPointerUp}
      onPointerCancel={() => (start.current = null)}
      className="relative isolate -mt-(--topbar-h) flex min-h-[max(34rem,88svh)] touch-pan-y items-end overflow-hidden"
    >
      {/* The still dissolves into the page's own light, below everything written on it. */}
      <div aria-hidden className="film-grain absolute inset-0 -z-10 bg-media-scrim [mask-image:linear-gradient(180deg,#000_calc(100%-12rem),transparent)]">
        <Artwork key={media.id} src={media.backdropUrl ?? media.posterUrl} alt="" loading="eager" fetchPriority="high" draggable={false} className="size-full object-[center_22%]" />
        <div className="absolute inset-0 bg-[linear-gradient(180deg,rgb(8_9_11/0.42)_0%,transparent_22%,transparent_38%,rgb(8_9_11/0.62)_74%,rgb(8_9_11/0.7)_100%)]" />
        <div className="absolute inset-0 bg-[radial-gradient(70%_80%_at_0%_100%,rgb(8_9_11/0.62),transparent_70%)]" />
      </div>

      <div key={media.id} className="w-full max-w-[52rem] animate-rise-in px-(--gutter) pt-[calc(var(--topbar-h)+4rem)] pb-48 lg:pb-52" aria-live="polite">
        <p className="text-[17px] font-semibold text-media-fg sm:text-[19px]">Bugün öne çıkanlar</p>
        <h1 id="home-hero-title" className="mt-1.5 line-clamp-3 text-[clamp(2.75rem,7vw,6rem)] leading-[1.02] font-bold tracking-[-0.035em] text-media-fg">
          {media.title}
        </h1>
        <p className="mt-3 max-w-xl text-[16.5px] leading-snug text-media-muted sm:text-[18px]">
          {[media.type === 'TvShow' ? 'Dizi' : 'Film', media.year, media.genres.slice(0, 2).join(', ')].filter(Boolean).join(' · ')}
        </p>

        <div className="mt-7 flex items-center gap-2.5">
          <ListButton media={media} inWatchlist={inWatchlist}>
            <Plus aria-hidden /> Listeme ekle
          </ListButton>
          <Link to={routes.media(media)} aria-label={`${media.title} sayfasını aç`} className={roundButton}>
            <ChevronRight aria-hidden className="size-6" />
          </Link>
        </div>
      </div>

      {items.length > 1 && (
        <div role="group" aria-label="Bugün öne çıkanlar" className="absolute bottom-[9.5rem] left-1/2 flex -translate-x-1/2 lg:right-(--gutter) lg:bottom-52 lg:left-auto lg:translate-x-0">
          {items.map((m, i) => (
            <button key={m.id} type="button" onClick={() => onShow(m)} aria-label={`${i + 1}. ${m.title}`} aria-current={i === at} className="group grid h-8 min-w-6 place-items-center px-1">
              <span className={cn('h-[7px] rounded-full bg-white transition-all duration-(--motion-base) ease-standard', i === at ? 'w-6' : 'w-[7px] opacity-45 group-hover:opacity-80')} />
            </button>
          ))}
        </div>
      )}
    </section>
  )
}

export function HomeHeroSkeleton() {
  return <Skeleton className="-mt-(--topbar-h) min-h-[max(34rem,88svh)] rounded-none" />
}
