import { cn } from '@/shared/lib/cn'
import { Artwork } from './Artwork'

/** The page's light: a title's still, blurred until only its colours are left, fading into the canvas. */
export function Ambient({ src, className }: { src: string | null | undefined; className?: string }) {
  if (!src) return null
  return (
    <div aria-hidden className={cn('pointer-events-none absolute inset-x-0 top-0 -z-10 h-[min(64rem,130vh)] overflow-hidden', className)}>
      <Artwork key={src} src={src} alt="" className="absolute inset-0 size-full scale-125 blur-[70px] saturate-150" />
      <div className="absolute inset-0 bg-canvas/55 light:bg-canvas/70" />
      <div className="absolute inset-0 bg-[linear-gradient(180deg,transparent_30%,var(--canvas)_100%)]" />
    </div>
  )
}
