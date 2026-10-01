import type { ReactNode } from 'react'
import { cn } from '@/shared/lib/cn'

interface ScrollRowProps {
  label: string
  className?: string
  children: ReactNode
  /** Rows without links/buttons (e.g. cast portraits) must be focusable so keyboard users can scroll them. */
  focusable?: boolean
}

/**
 * Horizontally scrolling row that bleeds to the right page edge (content keeps the left gutter).
 * Column sizing is supplied by the caller via `className` (grid-auto-columns).
 */
export function ScrollRow({ label, className, children, focusable = false }: ScrollRowProps) {
  return (
    <div
      role="list"
      aria-label={label}
      tabIndex={focusable ? 0 : undefined}
      className={cn(
        'scrollbar-none -mx-(--gutter) grid snap-x snap-mandatory scroll-px-(--gutter) grid-flow-col gap-3.5 overflow-x-auto overscroll-x-contain px-(--gutter) pb-1',
        className,
      )}
    >
      {children}
    </div>
  )
}
