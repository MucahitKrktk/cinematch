import { Star } from 'lucide-react'
import { formatRating, formatRuntime } from '@/entities/media/format'
import { MatchBadge } from '@/entities/media/ui/MatchBadge'
import { Artwork } from '@/shared/ui/Artwork'
import type { MediaDetail } from '../api/mediaDetailApi'
import type { DetailInteractions } from '../hooks/useDetailInteractions'
import { countryNames, formatVotes, typeLabel } from '../model/format'
import { DetailActions } from './DetailActions'

/** Artwork-first hero: large backdrop, restrained scrims, editorial title, compact facts and the actions. */
export function DetailHero({ detail, interactions }: { detail: MediaDetail; interactions: DetailInteractions }) {
  const meta = [
    detail.year?.toString(),
    detail.type === 'TvShow' ? typeLabel(detail.type) : formatRuntime(detail.runtimeMinutes),
    countryNames(detail.countries.slice(0, 2)).join(', ') || null,
  ].filter(Boolean)

  return (
    <section aria-labelledby="detail-title" className="relative isolate -mt-(--topbar-h) flex min-h-[clamp(34rem,78vh,48rem)] items-end overflow-hidden">
      <div aria-hidden className="film-grain absolute inset-0 -z-10 bg-media-scrim">
        <Artwork src={detail.backdropUrl ?? detail.posterUrl} alt="" loading="eager" fetchPriority="high" className="size-full object-[center_25%]" />
        <div className="absolute inset-0 bg-[linear-gradient(90deg,rgb(8_9_11/0.9)_0%,rgb(8_9_11/0.62)_32%,rgb(8_9_11/0.12)_65%,transparent_85%)] max-md:bg-media-scrim/45" />
        <div className="absolute inset-x-0 top-0 h-40 bg-[linear-gradient(180deg,rgb(8_9_11/0.6),transparent)]" />
        {/* Artwork-derived tint behind the copy; fades out before the hero edge so there is no seam. */}
        <div className="absolute inset-0 bg-[radial-gradient(55%_60%_at_18%_70%,color-mix(in_oklab,var(--ambient)_45%,transparent),transparent_75%)] opacity-70 light:opacity-40" />
        <div className="absolute inset-x-0 bottom-0 h-3/5 bg-[linear-gradient(0deg,var(--canvas)_4%,color-mix(in_oklab,var(--canvas)_55%,transparent)_45%,transparent)] light:bg-[linear-gradient(0deg,rgb(8_9_11/0.92),transparent)]" />
      </div>

      <div className="w-full animate-rise-in px-(--gutter) pt-[calc(var(--topbar-h)+4rem)] pb-10 sm:pb-12">
        <div className="max-w-3xl">
          <p className="text-eyebrow font-medium text-media-muted uppercase">
            {typeLabel(detail.type)}
            {detail.year && <> · {detail.year}</>}
          </p>
          <h1 id="detail-title" className="mt-4 font-display text-[clamp(2.6rem,5.2vw,4.9rem)] leading-[0.95] font-semibold text-balance text-media-fg">
            {detail.title}
          </h1>
          {detail.originalTitle && (
            <p className="mt-2 font-display text-[1.3rem] text-media-emphasis italic" lang={detail.originalLanguage ?? undefined}>
              {detail.originalTitle}
            </p>
          )}

          {meta.length > 0 && <p className="mt-5 text-[15px] text-media-muted">{meta.join(' · ')}</p>}

          <div className="mt-4 flex flex-wrap items-center gap-2">
            {detail.genres.map((genre) => (
              <span key={genre} className="rounded-full border border-white/12 bg-white/[0.07] px-3.5 py-1.5 text-[13px] text-media-fg backdrop-blur-md">
                {genre}
              </span>
            ))}
          </div>

          <div className="mt-5 flex flex-wrap items-center gap-x-5 gap-y-3">
            {detail.rating && (
              <p className="inline-flex items-center gap-2 text-media-fg">
                <Star aria-hidden className="size-[18px] fill-star text-star" />
                <span className="text-[20px] font-semibold tabular-nums">{formatRating(detail.rating.value)}</span>
                <span className="text-[13px] text-media-muted">
                  {detail.rating.source}
                  {detail.voteCount ? ` · ${formatVotes(detail.voteCount)}` : ''}
                </span>
              </p>
            )}
            {/* Members only: without an account the figure is not personal, so it is not called a match. */}
            {detail.userState !== null && (
              <span className="[&>span]:px-2.5 [&>span]:py-1.5 [&>span]:text-[13px]">
                <MatchBadge percent={detail.match.matchPercent} />
              </span>
            )}
          </div>

          <div className="mt-8">
            <DetailActions interactions={interactions} media={{ id: detail.id, title: detail.title }} />
          </div>
        </div>
      </div>
    </section>
  )
}
