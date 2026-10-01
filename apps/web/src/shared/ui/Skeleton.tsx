import type { HTMLAttributes } from 'react'
import { cn } from '@/shared/lib/cn'

export function Skeleton({ className, ...props }: HTMLAttributes<HTMLDivElement>) {
  return (
    <div
      aria-hidden
      className={cn(
        'animate-shimmer rounded-card bg-[linear-gradient(90deg,var(--surface)_25%,var(--surface-raised)_50%,var(--surface)_75%)] bg-[length:200%_100%]',
        className,
      )}
      {...props}
    />
  )
}
