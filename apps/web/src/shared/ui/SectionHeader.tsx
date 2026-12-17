import { ChevronRight } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'

interface SectionHeaderProps {
  id: string
  title: string
  to?: string
  action?: ReactNode
}

export function SectionHeader({ id, title, to, action }: SectionHeaderProps) {
  return (
    <div className="mb-4 flex items-end justify-between gap-4">
      <h2 id={id} className="min-w-0 text-section font-semibold tracking-[-0.01em] text-fg">
        {to ? (
          <Link to={to} className="group inline-flex items-center gap-1.5 rounded-md">
            {title}
            <ChevronRight
              aria-hidden
              className="size-5 text-fg-muted transition-transform duration-(--motion-fast) ease-standard group-hover:translate-x-0.5 group-hover:text-fg"
            />
          </Link>
        ) : (
          title
        )}
      </h2>
      {action}
    </div>
  )
}

export function SectionLink({ to, children }: { to: string; children: ReactNode }) {
  return (
    <Link
      to={to}
      className="inline-flex shrink-0 items-center gap-1 rounded-md pb-0.5 text-[13px] whitespace-nowrap text-fg-muted transition-colors duration-(--motion-fast) hover:text-fg"
    >
      {children}
      <ChevronRight aria-hidden className="size-4" />
    </Link>
  )
}
