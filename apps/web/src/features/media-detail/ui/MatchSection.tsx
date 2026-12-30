import { Link, useLocation } from 'react-router'
import type { MatchConfidence } from '@/entities/recommendation/model'
import { reasonText } from '@/entities/recommendation/reasonText'
import { loginPathFor } from '@/features/auth/model/returnTo'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import type { MediaDetail } from '../api/mediaDetailApi'
import { DetailSection } from './DetailSection'

const confidenceLevel: Record<MatchConfidence, { level: number; label: string }> = {
  None: { level: 1, label: 'Henüz düşük' },
  Low: { level: 1, label: 'Henüz düşük' },
  Medium: { level: 2, label: 'Orta' },
  High: { level: 3, label: 'Yüksek' },
}

/** Real engine output only: the percentage, its structured reason and how confident it is. */
export function MatchSection({ detail }: { detail: MediaDetail }) {
  const location = useLocation()
  const { matchPercent, confidence, reason } = detail.match
  const { level, label } = confidenceLevel[confidence]

  // Without an account the figure says nothing about the viewer, so it is not shown.
  if (detail.userState === null) {
    return (
      <DetailSection id="detail-match" title="Sana uygun mu?">
        <p className="max-w-xl text-[17px] leading-relaxed text-fg-muted">
          Bu yapımın zevkine ne kadar uyduğunu ve nedenini bir hesapla gösteririz; sana göre olanları söyledikçe tahmin keskinleşir.
        </p>
        <Link to={loginPathFor(location.pathname)} className={buttonVariants({ variant: 'quiet', className: 'mt-5' })}>
          Giriş yap
        </Link>
      </DetailSection>
    )
  }

  return (
    <section aria-labelledby="detail-match" className="flex animate-rise-in items-start gap-5 sm:gap-8">
      <h2 id="detail-match" className="sr-only">Neden sana uygun?</h2>
      <p className="shrink-0 text-[clamp(4rem,8vw,6.5rem)] leading-[0.92] font-bold tracking-[-0.045em] text-fg tabular-nums">
        <span className="sr-only">Sana </span>%{matchPercent}<span className="sr-only"> uygun</span>
      </p>
      <div className="min-w-0 pt-1 sm:pt-3">
        <p className="max-w-xl text-[17px] leading-snug text-fg sm:text-[20px]">{reasonText(reason, confidence)}</p>
        <div className="mt-3 flex flex-wrap items-center gap-x-3 gap-y-2 text-[13.5px] text-fg-muted">
          <span className="flex gap-1" aria-hidden>
            {[1, 2, 3].map((i) => (
              <span key={i} className={cn('h-1 w-5.5 rounded-full', i <= level ? 'bg-fg' : 'bg-line-strong')} />
            ))}
          </span>
          Güven: {label}
          {level < 2 && (
            <Link to={routes.swipe} className="font-semibold text-fg underline-offset-4 hover:underline">
              Birkaç film kaydır
            </Link>
          )}
        </div>
      </div>
    </section>
  )
}
