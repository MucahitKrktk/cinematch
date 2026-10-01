import { ArrowLeft, type LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'
import { cn } from '@/shared/lib/cn'
import { steps, type TonightStep } from '../model/choices'

export interface ChoiceOption {
  value: string
  label: string
  hint?: string | undefined
  Icon: LucideIcon
}

interface ChoiceStepProps {
  step: TonightStep
  title: ReactNode
  intro?: string
  /** Earlier answers, e.g. "Karanlık · Film". */
  summary?: string
  options: readonly ChoiceOption[]
  selected?: string | undefined
  onChoose: (value: string) => void
  onBack?: () => void
}

/** One quick, thumb-friendly question; answering moves on immediately (no "next" button). */
export function ChoiceStep({ step, title, intro, summary, options, selected, onChoose, onBack }: ChoiceStepProps) {
  const index = steps.indexOf(step)

  return (
    <div className="w-full max-w-3xl animate-rise-in">
      <div className="flex items-center gap-3">
        {onBack && (
          <button
            type="button"
            onClick={onBack}
            className="-ml-2 inline-flex h-9 items-center gap-1.5 rounded-full px-2.5 text-[13px] text-media-muted transition-colors duration-(--motion-fast) hover:bg-white/[0.08] hover:text-media-fg"
          >
            <ArrowLeft aria-hidden className="size-4" /> Geri
          </button>
        )}
        <p className="text-eyebrow font-medium text-media-muted uppercase">
          <span className="sr-only">Adım </span>
          {index + 1} / {steps.length}
        </p>
        <div aria-hidden className="flex gap-1.5">
          {steps.map((s, i) => (
            <span
              key={s}
              className={cn('h-1 w-7 rounded-full transition-colors duration-(--motion-slow)', i <= index ? 'bg-cream' : 'bg-white/15')}
            />
          ))}
        </div>
      </div>

      {summary && <p className="mt-4 text-[13px] text-media-muted">{summary}</p>}
      <h1 className="mt-4 font-display text-display font-semibold text-balance text-media-fg">{title}</h1>
      {intro && <p className="mt-4 max-w-md text-[16px] leading-snug text-media-muted">{intro}</p>}

      <div
        role="group"
        aria-label={typeof title === 'string' ? title : undefined}
        className={cn('mt-8 grid gap-2.5 sm:gap-3', options.length > 3 ? 'grid-cols-2 md:grid-cols-3' : 'sm:grid-cols-3')}
      >
        {options.map(({ value, label, hint, Icon }, i) => (
          <button
            key={value}
            type="button"
            aria-pressed={selected === value}
            onClick={() => onChoose(value)}
            style={{ animationDelay: `calc(var(--motion-slow) * ${0.06 * i})` }}
            className={cn(
              'group flex min-h-16 animate-rise-in items-center gap-3 rounded-[16px] border px-3.5 py-3 text-left backdrop-blur-md sm:min-h-[4.75rem] sm:px-4',
              'transition-[background-color,border-color,transform] duration-(--motion-fast) ease-standard active:scale-[0.98]',
              selected === value
                ? 'border-cream/70 bg-cream/15'
                : 'border-white/12 bg-media-scrim/45 hover:border-white/30 hover:bg-media-scrim/70',
            )}
          >
            <span className="grid size-10 shrink-0 place-items-center rounded-full bg-white/[0.08] text-media-fg transition-colors duration-(--motion-fast) group-hover:bg-white/[0.14]">
              <Icon aria-hidden className="size-[18px]" />
            </span>
            <span className="min-w-0">
              <span className="block text-[15px] leading-tight font-medium text-media-fg">{label}</span>
              {hint && <span className="mt-1 block text-[12.5px] leading-tight text-media-muted">{hint}</span>}
            </span>
          </button>
        ))}
      </div>
    </div>
  )
}
