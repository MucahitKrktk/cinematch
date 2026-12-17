import type { ReactNode } from 'react'
import { cn } from '@/shared/lib/cn'

export function FormAlert({ tone = 'error', children }: { tone?: 'error' | 'info'; children: ReactNode }) {
  return (
    <div
      role={tone === 'error' ? 'alert' : 'status'}
      className={cn(
        'animate-fade-in rounded-control border px-4 py-3 text-[13.5px] leading-snug',
        tone === 'error'
          ? 'border-dislike/30 bg-dislike/10 text-[#f4b1b3] light:text-[#b42328]'
          : 'border-line-strong bg-surface text-fg-muted',
      )}
    >
      {children}
    </div>
  )
}
