import { Tv } from 'lucide-react'
import { useInView } from '@/shared/lib/useInView'
import { Skeleton } from '@/shared/ui/Skeleton'
import type { Availability } from '../api/mediaDetailApi'
import { useAvailability } from '../hooks/useMediaDetail'
import { availabilityMessages, availabilityView, groupOffers } from '../model/availability'
import { DetailSection } from './DetailSection'

const COUNTRY = 'TR'

const chipClass = 'inline-flex items-center gap-2.5 rounded-control border border-line bg-surface/60 px-4 py-2.5 text-[14px] text-fg'

/** "Nerede izlenir?" from the streaming source (TMDB watch providers, data by JustWatch), by access type. Honest states: loading, none, could not find out. */
export function AvailabilitySection({ mediaId }: { mediaId: string }) {
  const [ref, inView] = useInView<HTMLElement>()
  const { data, isPending, isError, refetch } = useAvailability(mediaId, COUNTRY, inView)
  const view = availabilityView(data, isError)

  return (
    <DetailSection ref={ref} id="detail-availability" title="Nerede izlenir?">
      {!inView || isPending ? (
        <Skeleton className="h-[6.5rem]" />
      ) : view === 'offers' && data ? (
        <Offers availability={data} />
      ) : (
        <div className="flex items-start gap-4 rounded-card border border-line bg-surface/50 p-5">
          <span className="grid size-10 shrink-0 place-items-center rounded-full border border-line-strong text-fg-muted">
            <Tv aria-hidden className="size-[18px]" />
          </span>
          <div>
            <p className="text-[14.5px] leading-relaxed text-fg-muted">{availabilityMessages[view === 'offers' ? 'none' : view]}</p>
            {view === 'unavailable' && (
              <button type="button" onClick={() => void refetch()} className="mt-2 text-[13.5px] text-fg underline underline-offset-4 hover:text-emphasis">
                Tekrar dene
              </button>
            )}
            {view === 'none' && <Attribution infoUrl={null} />}
          </div>
        </div>
      )}
    </DetailSection>
  )
}

function Offers({ availability }: { availability: Availability }) {
  return (
    <div className="space-y-5">
      {groupOffers(availability.offers).map((group) => (
        <div key={group.type}>
          <p className="text-[12px] font-medium tracking-[0.12em] text-fg-subtle uppercase">{group.label}</p>
          <ul aria-label={group.label} className="mt-2 flex flex-wrap gap-2.5">
            {group.offers.map((offer) => (
              <li key={`${offer.service}-${offer.type}`}>
                {/* A link only when the source gave one for this service; TMDB does not, so these are plain labels. */}
                {offer.url ? (
                  <a href={offer.url} target="_blank" rel="noopener noreferrer" className={`${chipClass} hover:border-line-strong`}>
                    <Service offer={offer} />
                  </a>
                ) : (
                  <span className={chipClass}>
                    <Service offer={offer} />
                  </span>
                )}
              </li>
            ))}
          </ul>
        </div>
      ))}
      <Attribution infoUrl={availability.infoUrl} />
    </div>
  )
}

function Service({ offer }: { offer: Availability['offers'][number] }) {
  return (
    <>
      {offer.logoUrl && <img src={offer.logoUrl} alt="" className="size-6 rounded" loading="lazy" />}
      {offer.service}
    </>
  )
}

/** TMDB's terms require crediting JustWatch for watch-provider data. */
function Attribution({ infoUrl }: { infoUrl: string | null }) {
  return (
    <p className="mt-3 text-[12.5px] leading-relaxed text-fg-subtle">
      Platform bilgileri{' '}
      <a href="https://www.justwatch.com/" target="_blank" rel="noopener noreferrer" className="underline underline-offset-2 hover:text-fg-muted">
        JustWatch
      </a>
      {' '}tarafından sağlanır (TMDB aracılığıyla).
      {infoUrl && (
        <>
          {' '}
          <a href={infoUrl} target="_blank" rel="noopener noreferrer" className="underline underline-offset-2 hover:text-fg-muted">
            Tüm seçenekleri TMDB’de gör
          </a>
          .
        </>
      )}
    </p>
  )
}
