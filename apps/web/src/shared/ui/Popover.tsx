import { ChevronDown } from 'lucide-react'
import { useEffect, useId, useRef, type ReactNode } from 'react'
import { cn } from '@/shared/lib/cn'

interface PopoverProps {
  label: ReactNode
  /** Highlights the trigger when the filter has a value. */
  active?: boolean
  open: boolean
  onOpenChange: (open: boolean) => void
  children: ReactNode
  align?: 'start' | 'end'
  panelClassName?: string
}

/** Lightweight anchored panel for filter controls: closes on outside click and Escape, restores focus. */
export function Popover({ label, active, open, onOpenChange, children, align = 'start', panelClassName }: PopoverProps) {
  const root = useRef<HTMLDivElement>(null)
  const trigger = useRef<HTMLButtonElement>(null)
  const panelId = useId()

  useEffect(() => {
    if (!open) return
    const onPointerDown = (event: PointerEvent) => {
      if (!root.current?.contains(event.target as Node)) onOpenChange(false)
    }
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return
      onOpenChange(false)
      trigger.current?.focus()
    }
    document.addEventListener('pointerdown', onPointerDown)
    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('pointerdown', onPointerDown)
      document.removeEventListener('keydown', onKeyDown)
    }
  }, [open, onOpenChange])

  return (
    <div ref={root} className="relative">
      <button
        ref={trigger}
        type="button"
        aria-expanded={open}
        aria-controls={panelId}
        onClick={() => onOpenChange(!open)}
        className={cn(
          'inline-flex h-10 items-center gap-1.5 rounded-full border px-4 text-[13.5px] backdrop-blur-md',
          'transition-[background-color,border-color,color] duration-(--motion-fast) ease-standard',
          active ? 'border-fg/50 bg-overlay-active text-fg' : 'border-line bg-overlay-active text-fg-muted hover:border-line-strong hover:text-fg',
        )}
      >
        {label}
        <ChevronDown aria-hidden className={cn('size-3.5 transition-transform duration-(--motion-fast)', open && 'rotate-180')} />
      </button>
      {open && (
        <div
          id={panelId}
          role="dialog"
          className={cn(
            'absolute top-full z-40 mt-2 w-[min(22rem,calc(100vw-2rem))] animate-rise-in rounded-card border border-line-strong bg-surface p-4 shadow-lift',
            align === 'end' ? 'right-0' : 'left-0',
            panelClassName,
          )}
        >
          {children}
        </div>
      )}
    </div>
  )
}
