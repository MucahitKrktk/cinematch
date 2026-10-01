import { Artwork } from '@/shared/ui/Artwork'
import type { MediaDetail } from '../api/mediaDetailApi'
import { makers } from '../model/format'
import { DetailSection } from './DetailSection'

export function OverviewSection({ detail }: { detail: MediaDetail }) {
  const madeBy = makers(detail.credits)
  const madeByLabel = detail.type === 'TvShow' ? 'Yaratıcı' : 'Yönetmen'

  return (
    <DetailSection id="detail-overview" title="Özet">
      <div className="grid gap-10 lg:grid-cols-[13.5rem_minmax(0,1fr)]">
        <Artwork
          src={detail.posterUrl}
          alt={`${detail.title} afişi`}
          className="hidden aspect-[2/3] w-full rounded-card border border-line shadow-card lg:block"
        />
        <div className="max-w-[68ch]">
          {detail.tagline && (
            <p className="font-display text-[clamp(1.4rem,2.2vw,1.85rem)] leading-snug text-emphasis italic">“{detail.tagline}”</p>
          )}
          <p className="mt-4 text-[16.5px] leading-relaxed text-fg/90">
            {detail.overview ??
              (detail.detailsComplete ? 'Bu yapım için henüz bir özet yok.' : 'Özet hazırlanıyor; birazdan burada olacak.')}
          </p>
          {madeBy.length > 0 && (
            <p className="mt-6 text-[14px] text-fg-muted">
              {madeByLabel}: <span className="text-fg">{madeBy.map((c) => c.name).join(', ')}</span>
            </p>
          )}
        </div>
      </div>
    </DetailSection>
  )
}
