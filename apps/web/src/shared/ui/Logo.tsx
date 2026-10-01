import { cn } from '@/shared/lib/cn'

export function LogoMark({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 32 32" aria-hidden className={cn('size-7', className)}>
      <path
        d="M26.4 10.2A12 12 0 1 0 26.4 21.8"
        fill="none"
        stroke="currentColor"
        strokeWidth="3"
        strokeLinecap="round"
      />
      <circle cx="16" cy="16" r="5.2" fill="currentColor" />
    </svg>
  )
}

/** `onMedia` renders the logo in fixed light tones for placement over artwork. */
export function Logo({ withTagline = true, onMedia = false }: { withTagline?: boolean; onMedia?: boolean }) {
  return (
    <span className={cn('flex items-center gap-2.5', onMedia ? 'text-media-fg' : 'text-fg')}>
      <LogoMark />
      <span className="flex flex-col">
        <span className="font-display text-[1.45rem] leading-none font-semibold tracking-[-0.01em]">CineMatch</span>
        {withTagline && <span className={cn('mt-1 text-[9.5px] tracking-[0.02em] whitespace-nowrap', onMedia ? 'text-media-muted' : 'text-fg-subtle')}>Good films. Better moods.</span>}
      </span>
    </span>
  )
}
