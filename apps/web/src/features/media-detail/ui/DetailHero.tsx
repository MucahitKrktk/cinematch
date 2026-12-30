import { formatRating, formatRuntime } from '@/entities/media/format'
import { Artwork } from '@/shared/ui/Artwork'
import type { MediaDetail } from '../api/mediaDetailApi'
import type { DetailInteractions } from '../hooks/useDetailInteractions'
import { countryNames, formatVotes, typeLabel } from '../model/format'
import { DetailActions } from './DetailActions'

/** Artwork-first hero: the still from edge to edge, the title set large, two quiet lines of facts and the actions. */
export function DetailHero({ detail, interactions }: { detail: MediaDetail; interactions: DetailInteractions }) {
  const facts = [
    typeLabel(detail.type),
    detail.year?.toString(),
    detail.type === 'TvShow' ? null : formatRuntime(detail.runtimeMinutes),
    countryNames(detail.countries.slice(0, 2)).join(', ') || null,
  ].filter(Boolean)
  const rating = detail.rating && [`${detail.rating.source} ${formatRating(detail.rating.value)}`, detail.voteCount && formatVotes(detail.voteCount)].filter(Boolean).join(', ')

  return (
    <section
      data-theme="dark"
      aria-labelledby="detail-title"
      className="relative isolate z-10 -mt-(--topbar-h) flex min-h-[max(34rem,86svh)] items-end"
    >
      <div aria-hidden className="film-grain absolute inset-0 -z-10 overflow-hidden bg-media-scrim [mask-image:linear-gradient(180deg,#000_calc(100%-7rem),transparent)]">
        <Artwork src={detail.backdropUrl ?? detail.posterUrl} alt="" loading="eager" fetchPriority="high" className="size-full object-[center_22%]" />
        <div className="absolute inset-0 bg-[linear-gradient(180deg,rgb(8_9_11/0.42)_0%,transparent_22%,transparent_36%,rgb(8_9_11/0.62)_70%,rgb(8_9_11/0.74)_100%)]" />
        <div className="absolute inset-0 bg-[radial-gradient(70%_80%_at_0%_100%,rgb(8_9_11/0.62),transparent_70%)]" />
      </div>

      <div className="w-full max-w-[58rem] animate-rise-in px-(--gutter) pt-[calc(var(--topbar-h)+4rem)] pb-24 sm:pb-36">
        <h1 id="detail-title" className="text-[clamp(2.75rem,7vw,6rem)] leading-[1.02] font-bold tracking-[-0.035em] text-balance text-media-fg">
          {detail.title}
        </h1>
        {detail.originalTitle && (
          <p className="mt-2 text-[17px] text-media-muted" lang={detail.originalLanguage ?? undefined}>
            {detail.originalTitle}
          </p>
        )}
        <p className="mt-4 text-[16.5px] font-semibold text-media-fg">{facts.join(' · ')}</p>
        <p className="mt-1 text-[16.5px] text-media-muted">{[detail.genres.join(', '), rating].filter(Boolean).join(' · ')}</p>

        <div className="mt-7">
          <DetailActions interactions={interactions} media={{ id: detail.id, title: detail.title }} />
        </div>
      </div>
    </section>
  )
}
