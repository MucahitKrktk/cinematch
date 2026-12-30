import { useState } from 'react'
import { ChevronRight, Shuffle } from 'lucide-react'
import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { Artwork } from '@/shared/ui/Artwork'
import type { HomePick } from '../api/homeFeed'
import { currentPick, stepPick, tonightReason } from '../model/tonight'
import { ListButton } from './ListButton'
import { roundButton } from './roundButton'

/** "Bu akşam senin filmin": one answer for this member, why it is here, and another one a tap away. */
export function TonightSection({ picks, inWatchlist }: { picks: readonly HomePick[]; inWatchlist: readonly string[] }) {
  // The title on screen is held, so the feed refreshing after an action never swaps it away.
  const [held, setHeld] = useState<HomePick | null>(null)
  const pick = currentPick(picks, held)
  if (!pick) return null
  const { media } = pick
  return (
    <section data-theme="dark" aria-labelledby="home-tonight" className="relative isolate flex min-h-[27rem] items-end overflow-hidden rounded-[34px] bg-media-scrim lg:min-h-[32rem]">
      <div aria-hidden className="absolute inset-0 -z-10">
        <Artwork key={media.id} src={media.backdropUrl ?? media.posterUrl} alt="" className="size-full object-[center_25%]" />
        <div className="absolute inset-0 bg-[linear-gradient(180deg,transparent_18%,rgb(8_9_11/0.72)_68%,rgb(8_9_11/0.88)_100%)] lg:bg-[linear-gradient(75deg,rgb(8_9_11/0.88)_0%,rgb(8_9_11/0.6)_38%,transparent_72%)]" />
      </div>
      <div key={media.id} aria-live="polite" className="w-full max-w-[42rem] animate-rise-in p-6 sm:p-9 lg:p-11">
        <p className="text-[16px] font-semibold text-media-fg">{media.type === 'TvShow' ? 'Bu akşam senin dizin' : 'Bu akşam senin filmin'}</p>
        <h2 id="home-tonight" className="mt-1 line-clamp-3 text-[clamp(2.1rem,4.4vw,3.75rem)] leading-[1.04] font-bold tracking-[-0.03em] text-media-fg">
          {media.title}
        </h2>
        <p className="mt-2.5 max-w-xl text-[16px] leading-snug text-media-muted">{tonightReason(pick)}</p>
        <div className="mt-6 flex items-center gap-2.5">
          <ListButton media={media} inWatchlist={pick.source === 'Watchlist' || inWatchlist.includes(media.id)}>
            Bunu izleyeceğim
          </ListButton>
          {picks.length > 1 && (
            <button type="button" onClick={() => setHeld(stepPick(picks, pick, 1))} aria-label="Başka bir öneri göster" title="Başka bir öneri" className={roundButton}>
              <Shuffle aria-hidden className="size-5" />
            </button>
          )}
          <Link to={routes.media(media)} aria-label={`${media.title} sayfasını aç`} className={roundButton}>
            <ChevronRight aria-hidden className="size-6" />
          </Link>
        </div>
      </div>
    </section>
  )
}
