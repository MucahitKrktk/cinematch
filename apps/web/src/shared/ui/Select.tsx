import { ChevronDown } from 'lucide-react'
import type { SelectHTMLAttributes } from 'react'
import { cn } from '@/shared/lib/cn'

type SelectProps = SelectHTMLAttributes<HTMLSelectElement> & {
  /** Classes of the wrapper (layout: margins, `flex w-full` for a full-width field). */
  wrapperClassName?: string
}

/**
 * A native `<select>` (keyboard, mobile pickers and screen readers stay the browser's own) with its own chevron: the browser's
 * arrow sits against the right edge, so it is hidden and replaced by one placed 14 px in, with room reserved for it
 * so a long label never runs under it. Pass the visual classes (height, border, font, colours) as `className`.
 */
export function Select({ className, wrapperClassName, children, ...props }: SelectProps) {
  return (
    <span className={cn('relative inline-flex items-center', wrapperClassName)}>
      {/* The right padding comes last so it wins over any horizontal padding in `className`. */}
      <select className={cn('appearance-none', className, 'pr-10')} {...props}>
        {children}
      </select>
      <ChevronDown aria-hidden className="pointer-events-none absolute right-3.5 size-4 text-fg-muted" />
    </span>
  )
}
