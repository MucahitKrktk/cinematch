import type { ReactNode, Ref } from 'react'
import { cn } from '@/shared/lib/cn'

interface DetailSectionProps {
  id: string
  title: string
  children: ReactNode
  className?: string
  action?: ReactNode
  ref?: Ref<HTMLElement>
}

/** Section rhythm shared by the detail page (matches Home's section headers). */
export function DetailSection({ id, title, children, className, action, ref }: DetailSectionProps) {
  return (
    <section ref={ref} aria-labelledby={id} className={cn('animate-rise-in', className)}>
      <div className="mb-5 flex items-end justify-between gap-4">
        <h2 id={id} className="scroll-mt-[calc(var(--topbar-h)+1.5rem)] text-section font-semibold tracking-[-0.01em] text-fg">
          {title}
        </h2>
        {action}
      </div>
      {children}
    </section>
  )
}
