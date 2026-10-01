import { Link } from 'react-router'
import { initials } from '@/features/auth/model/initials'
import { routes } from '@/shared/config/routes'
import { Artwork } from '@/shared/ui/Artwork'
import { ScrollRow } from '@/shared/ui/ScrollRow'
import type { Credit, MediaDetail } from '../api/mediaDetailApi'
import { creditCaption } from '../model/format'
import { DetailSection } from './DetailSection'

const MAX_RENDERED = 24

function Portrait({ credit }: { credit: Credit }) {
  return credit.profileUrl ? (
    <Artwork src={credit.profileUrl} alt="" className="aspect-[2/3] w-full rounded-card border border-line object-top" />
  ) : (
    <div aria-hidden className="grid aspect-[2/3] w-full place-items-center rounded-card border border-line bg-[radial-gradient(120%_90%_at_30%_20%,var(--surface-raised),var(--surface))]">
      <span className="font-display text-[2rem] font-semibold text-fg-subtle">{initials(credit.name)}</span>
    </div>
  )
}

export function CastSection({ detail }: { detail: MediaDetail }) {
  const credits = detail.credits.slice(0, MAX_RENDERED)
  if (credits.length === 0) {
    return detail.detailsComplete ? null : (
      <DetailSection id="detail-cast" title="Oyuncular ve Ekip">
        <p className="text-[14.5px] text-fg-muted">Oyuncu ve ekip bilgileri hazırlanıyor.</p>
      </DetailSection>
    )
  }

  return (
    <DetailSection id="detail-cast" title="Oyuncular ve Ekip">
      <ScrollRow focusable label="Oyuncular ve ekip" className="auto-cols-[7.75rem] sm:auto-cols-[8.75rem]">
        {credits.map((credit) => (
          <div role="listitem" key={`${credit.personId}-${credit.role}`} className="snap-start">
            {/* No person page yet: the card opens Discover filtered to this person's titles. */}
            <Link to={routes.personTitles(credit.personId)} className="group block rounded-card focus-visible:outline-2 focus-visible:outline-offset-2">
              <Portrait credit={credit} />
              <p className="mt-2.5 line-clamp-2 text-[14px] leading-tight font-semibold text-fg group-hover:underline">{credit.name}</p>
              <p className="mt-1 line-clamp-2 text-[12.5px] leading-snug text-fg-muted">{creditCaption(credit)}</p>
            </Link>
          </div>
        ))}
      </ScrollRow>
    </DetailSection>
  )
}
