import { cn } from '@/shared/lib/cn'
import type { MatchConfidence } from '../api/swipeApi'
import { progressCopy } from '@/entities/recommendation/reasonText'
import { countFontPx, formatCount } from '../model/count'

/**
 * How many titles were evaluated: a plain, ever-growing count inside a thin green circle. The circle is only decoration —
 * it never fills, resets or shows a percentage (Swipe has no goal or limit), so it is not a progressbar.
 */
export function EvaluationCount({ value, compact = false, className }: { value: number; compact?: boolean; className?: string }) {
  const text = formatCount(value)
  return (
    <div className={cn('relative grid shrink-0 place-content-center text-center leading-none whitespace-nowrap', compact ? 'size-[4.25rem]' : 'size-20', className)}>
      <span aria-hidden data-decoration="ring" className="absolute inset-0 rounded-full border-2 border-like/70" />
      <span className="font-semibold text-fg tabular-nums" style={{ fontSize: countFontPx(text, compact) }}>
        {text}
      </span>
      <span className={cn('mt-0.5 text-fg-muted', compact ? 'text-[8px]' : 'text-[9.5px]')}>değerlendirme</span>
    </div>
  )
}

export function SessionProgress({ evaluated, confidence }: { evaluated: number; confidence: MatchConfidence }) {
  const copy = progressCopy(confidence)
  return (
    <div className="flex w-full max-w-[18rem] items-center gap-4 rounded-card border border-line bg-surface/55 p-4 backdrop-blur-md">
      <EvaluationCount value={evaluated} />
      <div className="min-w-0">
        <p className="text-[15px] font-semibold text-fg">{copy.title}</p>
        <p className="mt-1 text-[12.5px] leading-snug text-fg-muted">{copy.body}</p>
      </div>
    </div>
  )
}
