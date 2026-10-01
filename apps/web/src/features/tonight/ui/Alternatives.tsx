import { ChevronRight } from 'lucide-react'
import { formatMediaMeta } from '@/entities/media/format'
import { MatchBadge } from '@/entities/media/ui/MatchBadge'
import { RatingBadge } from '@/entities/media/ui/RatingBadge'
import { Artwork } from '@/shared/ui/Artwork'
import type { TonightPick } from '../api/tonightApi'

/** At most two, deliberately quieter than the decision; choosing one makes it tonight's pick. */
export function Alternatives({ picks, onChoose }: { picks: readonly TonightPick[]; onChoose: (pick: TonightPick) => void }) {
  if (picks.length === 0) return null

  return (
    <section aria-labelledby="tonight-alternatives" className="px-(--gutter) pt-2 pb-16">
      <h2 id="tonight-alternatives" className="text-[17px] font-semibold text-fg">
        Ya da <em className="font-display text-[1.25em] font-medium text-emphasis">bunlardan biri</em>
      </h2>
      <ul className="mt-4 grid grid-cols-1 gap-3 md:grid-cols-2 xl:max-w-5xl">
        {picks.map((pick, i) => (
          <li key={pick.media.id} className="animate-rise-in" style={{ animationDelay: `calc(var(--motion-slow) * ${0.6 + 0.12 * i})` }}>
            <button
              type="button"
              onClick={() => onChoose(pick)}
              aria-label={`${pick.media.title} — bunu seç`}
              className="group flex w-full items-center gap-3.5 rounded-card border border-line bg-surface/60 p-2.5 text-left transition-[background-color,border-color] duration-(--motion-base) ease-standard hover:border-line-strong hover:bg-surface-raised/70 sm:gap-4"
            >
              <span className="relative aspect-video w-28 shrink-0 overflow-hidden rounded-[8px] bg-surface sm:w-36">
                <Artwork
                  src={pick.media.backdropSmallUrl ?? pick.media.posterSmallUrl}
                  alt=""
                  className="absolute inset-0 size-full transition-transform duration-(--motion-poster) ease-standard group-hover:scale-[1.04]"
                />
              </span>
              <span className="min-w-0 flex-1">
                <span className="block truncate text-[15px] font-medium text-fg">{pick.media.title}</span>
                <span className="mt-0.5 block truncate text-[12.5px] text-fg-subtle">
                  {[formatMediaMeta(pick.media), pick.media.genres[0]].filter(Boolean).join(' · ')}
                </span>
                <span className="mt-2 flex items-center gap-2.5">
                  {pick.media.rating && <span className="[&>span]:text-fg"><RatingBadge rating={pick.media.rating} /></span>}
                  {pick.matchPercent != null && <MatchBadge percent={pick.matchPercent} surface />}
                </span>
              </span>
              <ChevronRight aria-hidden className="mr-1 size-4 shrink-0 text-fg-subtle transition-transform duration-(--motion-fast) group-hover:translate-x-0.5" />
            </button>
          </li>
        ))}
      </ul>
    </section>
  )
}
