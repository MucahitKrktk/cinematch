import { cn } from '@/shared/lib/cn'

interface SegmentedControlProps<T extends string> {
  label: string
  value: T
  options: readonly { value: T; label: string }[]
  onChange: (value: T) => void
  className?: string
}

/** Pill radio group (Discover type, Trends window/type): one choice, answered on tap. */
export function SegmentedControl<T extends string>({ label, value, options, onChange, className }: SegmentedControlProps<T>) {
  return (
    <div role="radiogroup" aria-label={label} className={cn('flex h-10 items-center gap-0.5 rounded-full border border-line bg-surface/60 p-1', className)}>
      {options.map((o) => (
        <button
          key={o.value}
          type="button"
          role="radio"
          aria-checked={value === o.value}
          onClick={() => onChange(o.value)}
          className={cn(
            'h-8 rounded-full px-3.5 text-[13.5px] transition-colors duration-(--motion-fast) ease-standard',
            value === o.value ? 'bg-surface-raised text-fg shadow-[inset_0_0_0_1px_var(--line-strong)]' : 'text-fg-muted hover:text-fg',
          )}
        >
          {o.label}
        </button>
      ))}
    </div>
  )
}
