import { progressCopy } from '@/entities/recommendation/reasonText'
import type { MatchConfidence } from '../api/swipeApi'
import { formatCount } from '../model/count'

/** How many titles were answered: a plain, ever-growing count. Swipe has no goal or limit, so nothing here fills up. */
export function SessionProgress({ evaluated, confidence }: { evaluated: number; confidence: MatchConfidence }) {
  const copy = progressCopy(confidence)
  return (
    <div className="max-w-[18rem]">
      <p className="text-[15px] text-fg-muted">
        <span className="text-[44px] leading-none font-bold tracking-[-0.03em] text-fg tabular-nums">{formatCount(evaluated)}</span> kaydırma
      </p>
      <p className="mt-3 text-[16px] font-semibold text-fg">{copy.title}</p>
      <p className="mt-0.5 text-[14px] leading-snug text-fg-muted">{copy.body}</p>
    </div>
  )
}
