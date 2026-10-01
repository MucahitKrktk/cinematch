import { Info, Play, RefreshCw, Star } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import type { MoodKey } from '@/entities/mood/moods'
import { formatRating, formatRuntime } from '@/entities/media/format'
import { MatchBadge } from '@/entities/media/ui/MatchBadge'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import type { TonightPick } from '../api/tonightApi'
import { pickReason, relaxationNotice } from '../model/copy'
import { TonightWatchlistButton } from './TonightWatchlistButton'

interface DecisionHeroProps {
  pick: TonightPick
  mood: MoodKey
  /** Choices bar rendered above the decision. */
  header: ReactNode
  /** Reroll control, or the "other paths" panel once rerolls are used up. */
  next: ReactNode
  busy: boolean
  onAccept: (pick: TonightPick) => void
}

const stagger = (step: number) => ({ animationDelay: `calc(var(--motion-slow) * ${0.12 * step})` })

/** The decision: one dominant title, a short "why", one obvious CTA. */
export function DecisionHero({ pick, mood, header, next, busy, onAccept }: DecisionHeroProps) {
  const { media } = pick
  const runtime = media.type === 'TvShow'
    ? ['Dizi', media.runtimeMinutes ? `bölüm ${media.runtimeMinutes} dk` : null]
    : [formatRuntime(media.runtimeMinutes)]
  const meta = [media.year?.toString(), ...runtime].filter(Boolean).join(' · ')
  const notice = relaxationNotice(pick.relaxed, media.type)

  return (
    <div
      aria-busy={busy || undefined}
      className={cn('flex flex-1 flex-col transition-opacity duration-(--motion-base) ease-standard', busy && 'opacity-60')}
    >
      {header}

      <div key={media.id} className="mt-auto flex items-end gap-10 pt-12 xl:gap-14">
        <div className="min-w-0 max-w-3xl flex-1">
          <p className="animate-rise-in text-eyebrow font-medium text-media-muted uppercase">Bu akşam için seçimimiz</p>
          <h1
            id="tonight-title"
            style={stagger(1)}
            className="mt-4 animate-rise-in font-display text-[clamp(2.7rem,5.8vw,5.4rem)] leading-[0.95] font-semibold text-balance text-media-fg"
          >
            {media.title}
          </h1>

          <div style={stagger(2)} className="mt-5 flex animate-rise-in flex-wrap items-center gap-x-4 gap-y-3">
            {meta && <p className="text-[15px] text-media-muted">{meta}</p>}
            {media.rating && (
              <p className="inline-flex items-center gap-1.5 text-media-fg" title={`${media.rating.source} puanı`}>
                <Star aria-hidden className="size-4 fill-star text-star" />
                <span className="text-[16px] font-semibold tabular-nums">{formatRating(media.rating.value)}</span>
                <span className="sr-only">{media.rating.source} puanı</span>
              </p>
            )}
            {pick.matchPercent != null && (
              <span className="[&>span]:px-2.5 [&>span]:py-1.5 [&>span]:text-[13px]">
                <MatchBadge percent={pick.matchPercent} />
              </span>
            )}
          </div>
          <div style={stagger(2)} className="mt-3.5 flex animate-rise-in flex-wrap gap-2">
            {media.genres.map((genre) => (
              <span key={genre} className="rounded-full border border-white/12 bg-white/[0.07] px-3 py-1 text-[12.5px] text-media-fg backdrop-blur-md">
                {genre}
              </span>
            ))}
          </div>

          <div style={stagger(3)} className="mt-6 max-w-xl animate-rise-in border-l-2 border-cream/60 pl-4">
            <p className="text-[11.5px] font-medium tracking-[0.18em] text-media-muted uppercase">Neden bu?</p>
            <p className="mt-1.5 text-[15.5px] leading-relaxed text-media-fg sm:text-[16.5px]">{pickReason(pick.reason, mood, media.type)}</p>
            {notice && (
              <p className="mt-2.5 flex items-start gap-2 text-[13px] leading-snug text-media-muted">
                <Info aria-hidden className="mt-px size-3.5 shrink-0" />
                {notice}
              </p>
            )}
          </div>

          {pick.overview && (
            <p style={stagger(3)} className="mt-4 line-clamp-2 max-w-xl animate-rise-in text-[14.5px] leading-relaxed text-media-muted max-sm:hidden">
              {pick.overview}
            </p>
          )}

          <div style={stagger(4)} className="mt-7 flex animate-rise-in flex-col gap-2.5 sm:flex-row sm:flex-wrap sm:items-center sm:gap-3">
            <Button variant="primary" onClick={() => onAccept(pick)} className="max-sm:h-12 max-sm:w-full">
              <Play aria-hidden className="fill-current" />
              Bunu İzle
            </Button>
            <div className="flex gap-2.5 sm:gap-3">
              <Link to={routes.movie(media.id)} className={buttonVariants({ variant: 'secondary', className: 'max-sm:flex-1 max-sm:px-4' })}>
                Detayları Gör
              </Link>
              <TonightWatchlistButton key={media.id} pick={pick} className="max-sm:flex-1" />
            </div>
          </div>

          <div style={stagger(5)} className="mt-4 animate-rise-in">{next}</div>
        </div>

        <div style={stagger(2)} className="hidden w-[13.5rem] shrink-0 animate-rise-in lg:block xl:w-[15.5rem]">
          <div className="aspect-[2/3] overflow-hidden rounded-[14px] border border-white/15 bg-media-scrim shadow-lift">
            <Artwork src={media.posterUrl} alt={`${media.title} afişi`} loading="eager" className="size-full" />
          </div>
        </div>
      </div>
    </div>
  )
}

export function RerollButton({ onClick, busy }: { onClick: () => void; busy: boolean }) {
  return (
    <button
      type="button"
      onClick={onClick}
      disabled={busy}
      className="-ml-2 inline-flex h-10 items-center gap-2 rounded-full px-3 text-[14px] text-media-muted transition-[background-color,color,transform] duration-(--motion-fast) ease-standard hover:bg-white/[0.08] hover:text-media-fg active:scale-[0.98] disabled:opacity-60"
    >
      <RefreshCw aria-hidden className={cn('size-4', busy && 'animate-spin')} />
      Başka Bir Şey Seç
    </button>
  )
}
