import { cn } from '@/shared/lib/cn'
import type { MatchConfidence } from '../api/swipeApi'
import { SESSION_SIZE } from '../model/deck'
import { progressCopy } from '@/entities/recommendation/reasonText'

export function ProgressRing({ value, size = 64, className }: { value: number; size?: number; className?: string }) {
  const stroke = size > 50 ? 4 : 3
  const radius = (size - stroke) / 2
  const circumference = 2 * Math.PI * radius
  const ratio = Math.min(1, value / SESSION_SIZE)

  return (
    <div
      role="progressbar"
      aria-valuemin={0}
      aria-valuemax={SESSION_SIZE}
      aria-valuenow={value}
      aria-label={`${SESSION_SIZE} filmden ${value} tanesi değerlendirildi`}
      className={cn('relative shrink-0', className)}
      style={{ width: size, height: size }}
    >
      <svg viewBox={`0 0 ${size} ${size}`} className="-rotate-90" aria-hidden>
        <circle cx={size / 2} cy={size / 2} r={radius} fill="none" stroke="var(--line-strong)" strokeWidth={stroke} />
        <circle
          cx={size / 2}
          cy={size / 2}
          r={radius}
          fill="none"
          stroke="var(--color-like)"
          strokeWidth={stroke}
          strokeLinecap="round"
          strokeDasharray={circumference}
          strokeDashoffset={circumference * (1 - ratio)}
          className="transition-[stroke-dashoffset] duration-(--motion-slow) ease-emphasized"
        />
      </svg>
      <span className="absolute inset-0 grid place-content-center text-center leading-none" aria-hidden>
        <span className={cn('font-semibold text-fg tabular-nums', size > 50 ? 'text-[18px]' : 'text-[13px]')}>{value}</span>
        {size > 50 && <span className="mt-0.5 text-[10.5px] text-fg-muted">/{SESSION_SIZE}</span>}
      </span>
    </div>
  )
}

export function SessionProgress({ evaluated, confidence }: { evaluated: number; confidence: MatchConfidence }) {
  const copy = progressCopy(confidence)
  return (
    <div className="flex w-full max-w-[18rem] items-center gap-4 rounded-card border border-line bg-surface/55 p-4 backdrop-blur-md">
      <ProgressRing value={evaluated} />
      <div className="min-w-0">
        <p className="text-[15px] font-semibold text-fg">{copy.title}</p>
        <p className="mt-1 text-[12.5px] leading-snug text-fg-muted">{copy.body}</p>
      </div>
    </div>
  )
}
