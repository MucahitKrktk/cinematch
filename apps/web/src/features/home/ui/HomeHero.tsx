import { useRef, type PointerEvent } from 'react'
import { Play, Shuffle, Compass } from 'lucide-react'
import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import type { RecommendedMedia } from '../api/homeFeed'
import type { Rotation } from '../hooks/useRotatingIndex'
import { HeroBackdrop } from './HeroBackdrop'
import { HeroCaption } from './HeroCaption'
import { MoodChips } from './MoodChips'

const SWIPE_PX = 48

interface HomeHeroProps {
  /** Signed-in member: the copy may promise personal picks. */
  personal: boolean
  featured: readonly RecommendedMedia[]
  rotation: Rotation
}

export function HomeHero({ featured, rotation, personal }: HomeHeroProps) {
  const items = featured.map((f) => f.media)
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
    if (Math.abs(dx) >= SWIPE_PX && Math.abs(dx) > Math.abs(event.clientY - from.y)) rotation.step(dx < 0 ? 1 : -1)
  }

  return (
    <section
      aria-labelledby="home-hero-title"
      onPointerDown={onPointerDown}
      onPointerUp={onPointerUp}
      onPointerCancel={() => (start.current = null)}
      onPointerEnter={rotation.pause}
      onPointerLeave={rotation.resume}
      onFocusCapture={rotation.pause}
      onBlurCapture={rotation.resume}
      className="relative isolate touch-pan-y -mt-(--topbar-h) overflow-hidden"
    >
      <HeroBackdrop items={items} activeIndex={rotation.index} />

      <div className="relative flex min-h-[27rem] flex-col justify-end gap-8 px-(--gutter) pt-[calc(var(--topbar-h)+1.5rem)] pb-7 md:flex-row md:items-end md:justify-between min-[1800px]:min-h-[32rem]">
        <div className="animate-rise-in">
          <p className="text-eyebrow font-medium text-media-muted uppercase">{personal ? 'Bu gece sana özel' : 'Bu gece ne izlesem'}</p>
          <h1 id="home-hero-title" className="mt-4 font-display text-display font-semibold text-media-fg">
            Farklı dünyalara
            <br />
            <em className="text-media-emphasis">hazır mısın?</em>
          </h1>
          <p className="mt-5 max-w-[23rem] text-[17px] leading-snug text-media-muted">
            {personal ? 'Zevkine göre seçilmiş yapımlarla yeni hikâyeler seni bekliyor.' : 'Giriş yap, önerileri kendi zevkine göre kişiselleştirelim.'}
          </p>

          <div className="mt-6 flex flex-wrap gap-3">
            <Link to={routes.tonight} className={buttonVariants({ variant: 'primary' })}>
              <Play aria-hidden className="fill-current" />
              Bana bir şey seç
            </Link>
            {personal ? (
              <Link to={routes.swipe} className={buttonVariants({ variant: 'secondary' })}>
                <Shuffle aria-hidden />
                Film Swipe
              </Link>
            ) : (
              // Film Swipe needs an account (it records every decision); a guest's second step is browsing.
              <Link to={routes.discover} className={buttonVariants({ variant: 'secondary' })}>
                <Compass aria-hidden />
                Keşfet
              </Link>
            )}
          </div>

          <div className="mt-5">
            <MoodChips />
          </div>
        </div>

        <div>
          <HeroCaption items={items} activeIndex={rotation.index} onSelect={rotation.select} />
        </div>
      </div>
    </section>
  )
}
