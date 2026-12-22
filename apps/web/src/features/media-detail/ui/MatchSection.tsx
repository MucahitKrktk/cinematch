import { Link, useLocation } from 'react-router'
import { reasonText } from '@/entities/recommendation/reasonText'
import type { MatchConfidence } from '@/entities/recommendation/model'
import { loginPathFor } from '@/features/auth/model/returnTo'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import type { MediaDetail } from '../api/mediaDetailApi'
import { DetailSection } from './DetailSection'

const confidenceLevel: Record<MatchConfidence, { level: number; label: string }> = {
  None: { level: 0, label: 'Kişisel veri yok' },
  Low: { level: 1, label: 'Düşük' },
  Medium: { level: 2, label: 'Orta' },
  High: { level: 3, label: 'Yüksek' },
}

/** Real engine output only: the percentage, its structured reason and how confident it is. */
export function MatchSection({ detail }: { detail: MediaDetail }) {
  const location = useLocation()
  const signedIn = detail.userState !== null
  const { matchPercent, confidence, reason } = detail.match
  const { level, label } = confidenceLevel[confidence]

  if (!signedIn) {
    return (
      <DetailSection id="detail-match" title="Sana uygun mu?">
        <div className="flex flex-col gap-4 rounded-card border border-line bg-surface/50 p-6 backdrop-blur-md sm:flex-row sm:items-center sm:justify-between sm:gap-8">
          <p className="max-w-xl text-[15.5px] leading-relaxed text-fg-muted">
            Bu yapımın zevkine ne kadar uyduğunu ve nedenini bir hesapla gösteririz; beğendiklerin arttıkça tahmin keskinleşir.
          </p>
          <Link to={loginPathFor(location.pathname)} className={buttonVariants({ variant: 'secondary', className: 'shrink-0 border-line-strong bg-surface text-fg' })}>
            Giriş yap
          </Link>
        </div>
      </DetailSection>
    )
  }

  return (
    <DetailSection id="detail-match" title="Neden sana uygun?">
      <div className="flex flex-col gap-6 rounded-card border border-line bg-surface/50 p-6 backdrop-blur-md sm:flex-row sm:items-center sm:gap-8">
        <p className="flex shrink-0 items-baseline gap-3">
          <span className="font-display text-[2.72rem] leading-none font-semibold text-fg tabular-nums">%{matchPercent}</span>
          <span className="text-[15px] text-fg-muted">Sana uygun</span>
        </p>
        <div className="min-w-0 flex-1 sm:border-l sm:border-line sm:pl-8">
          <p className="text-[16px] leading-relaxed text-fg">
            {reasonText(reason, confidence)}
          </p>
          <div className="mt-4 flex flex-wrap items-center gap-x-4 gap-y-2 text-[13px] text-fg-muted">
            <span className="inline-flex items-center gap-2">
              Tahmin güveni
              <span className="flex gap-1" aria-label={`Tahmin güveni: ${label}`} role="img">
                {[1, 2, 3].map((i) => (
                  <span key={i} className={cn('h-1.5 w-5 rounded-full', i <= level ? 'bg-like' : 'bg-line-strong')} />
                ))}
              </span>
              <span className="text-fg">{label}</span>
            </span>
            {level < 2 && (
              <Link to={routes.swipe} className="font-medium text-fg underline-offset-4 hover:underline">
                Birkaç film daha değerlendir
              </Link>
            )}
          </div>
        </div>
      </div>
    </DetailSection>
  )
}
