import { Star } from 'lucide-react'
import { useState } from 'react'
import { MAX_RATING } from '@/entities/review/model'
import { cn } from '@/shared/lib/cn'

interface RatingControlProps {
  /** The viewer's current rating. */
  value: number | null
  /** Choosing the current value again removes the rating. */
  onChange: (rating: number | null) => void
  busy?: boolean
}

/** Ten stars: a click rates, a click on the current value removes it; hovering previews. Labelled buttons, so keyboard and screen readers work. */
export function RatingControl({ value, onChange, busy = false }: RatingControlProps) {
  const [hover, setHover] = useState<number | null>(null)
  const shown = hover ?? value ?? 0

  return (
    <div role="group" aria-label="Puanın (1–10)" aria-busy={busy || undefined} className="flex flex-wrap items-center gap-x-0.5" onPointerLeave={() => setHover(null)}>
      {Array.from({ length: MAX_RATING }, (_, i) => i + 1).map((n) => (
        <button
          key={n}
          type="button"
          disabled={busy}
          aria-pressed={value === n}
          aria-label={value === n ? `${n} puanını kaldır` : `${n} puan ver`}
          onPointerEnter={() => setHover(n)}
          onFocus={() => setHover(n)}
          onBlur={() => setHover(null)}
          onClick={() => onChange(value === n ? null : n)}
          className="grid size-8 place-items-center rounded-full transition-transform duration-(--motion-fast) hover:scale-110 focus-visible:scale-110 disabled:opacity-60 sm:size-9"
        >
          <Star aria-hidden className={cn('size-[22px] transition-colors duration-(--motion-fast)', n <= shown ? 'fill-star text-star' : 'text-fg-subtle')} />
        </button>
      ))}
    </div>
  )
}
