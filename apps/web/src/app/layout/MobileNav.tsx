import { X } from 'lucide-react'
import { useEffect, useRef } from 'react'
import { useFocusTrap } from '@/shared/lib/useFocusTrap'
import { cn } from '@/shared/lib/cn'
import { SidebarContent } from './SidebarContent'

interface MobileNavProps {
  open: boolean
  onClose: () => void
}

/** Off-canvas navigation below the `lg` breakpoint. */
export function MobileNav({ open, onClose }: MobileNavProps) {
  const closeRef = useRef<HTMLButtonElement>(null)
  const dialogRef = useRef<HTMLDivElement>(null)
  useFocusTrap(dialogRef, open)

  useEffect(() => {
    if (!open) return
    const previous = document.activeElement as HTMLElement | null
    closeRef.current?.focus()
    const onKeyDown = (event: KeyboardEvent) => event.key === 'Escape' && onClose()
    window.addEventListener('keydown', onKeyDown)
    document.body.style.overflow = 'hidden'
    return () => {
      window.removeEventListener('keydown', onKeyDown)
      document.body.style.overflow = ''
      previous?.focus()
    }
  }, [open, onClose])

  return (
    <div className={cn('fixed inset-0 z-50 lg:hidden', !open && 'pointer-events-none')} inert={!open}>
      <div
        aria-hidden
        onClick={onClose}
        className={cn(
          'absolute inset-0 bg-black/60 transition-opacity duration-(--motion-base) ease-standard',
          open ? 'opacity-100' : 'opacity-0',
        )}
      />
      <div
        ref={dialogRef}
        role="dialog"
        aria-modal="true"
        aria-label="Menü"
        className={cn(
          'absolute inset-y-0 left-0 w-[17rem] max-w-[85vw] border-r border-line bg-sidebar shadow-lift',
          'transition-transform duration-(--motion-slow) ease-emphasized',
          open ? 'translate-x-0' : '-translate-x-full',
        )}
      >
        <button
          ref={closeRef}
          type="button"
          onClick={onClose}
          aria-label="Menüyü kapat"
          className="absolute top-6 right-3 z-10 grid size-9 place-items-center rounded-full text-fg-muted hover:bg-overlay-hover hover:text-fg"
        >
          <X aria-hidden className="size-5" />
        </button>
        <SidebarContent onNavigate={onClose} />
      </div>
    </div>
  )
}
