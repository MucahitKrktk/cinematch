import { useId, type ReactNode } from 'react'
import { cn } from '@/shared/lib/cn'

export function SettingsSection({
  title,
  description,
  danger = false,
  children,
}: {
  title: string
  description: ReactNode
  danger?: boolean
  children: ReactNode
}) {
  const id = useId()
  return (
    <section
      aria-labelledby={id}
      className={cn('animate-rise-in rounded-card border bg-surface/40 p-5 sm:p-6', danger ? 'border-dislike/30' : 'border-line')}
    >
      <h2 id={id} className="font-display text-[1.55rem] leading-tight font-semibold text-fg">
        {title}
      </h2>
      <p className="mt-1.5 max-w-xl text-[14px] leading-relaxed text-fg-muted">{description}</p>
      <div className="mt-5">{children}</div>
    </section>
  )
}
