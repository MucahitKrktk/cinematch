import { Link, useLocation } from 'react-router'
import { reasonText } from '@/entities/recommendation/reasonText'
import type { MatchConfidence } from '@/entities/recommendation/model'
import { loginPathFor } from '@/features/auth/model/returnTo'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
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

  return (
    <DetailSection id="detail-match" title={signedIn ? 'Neden sana uygun?' : 'Genel eşleşme'}>
      <div className="flex flex-col gap-6 rounded-card border border-line bg-surface/50 p-6 backdrop-blur-md sm:flex-row sm:items-center sm:gap-8">
        <p className="flex shrink-0 items-baseline gap-3">
          <span className="font-display text-[3.4rem] leading-none font-semibold text-fg tabular-nums">%{matchPercent}</span>
          <span className="text-[15px] text-fg-muted">{signedIn ? 'Sana uygun' : 'Uyum'}</span>
        </p>
        <div className="min-w-0 flex-1 sm:border-l sm:border-line sm:pl-8">
          <p className="text-[16px] leading-relaxed text-fg">
            {signedIn
              ? reasonText(reason, confidence)
              : 'Puanı ve izlenme yoğunluğuna göre hesaplandı. Giriş yaparsan oran senin zevkine göre kişiselleşir.'}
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
            {!signedIn && (
              <Link to={loginPathFor(location.pathname)} className="font-medium text-fg underline-offset-4 hover:underline">
                Giriş yap
              </Link>
            )}
            {signedIn && level < 2 && (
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
