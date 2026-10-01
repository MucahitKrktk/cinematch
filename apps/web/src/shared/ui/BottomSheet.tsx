import { X } from 'lucide-react'
import { useEffect, useRef, type ReactNode } from 'react'
import { createPortal } from 'react-dom'
import { useFocusTrap } from '@/shared/lib/useFocusTrap'
import { Button } from '@/shared/ui/Button'

/** Mobile filters: one compact bottom sheet instead of a wall of controls. Filters apply live. */
export function BottomSheet({ open, onClose, total, children, title = 'Filtreler' }: { open: boolean; onClose: () => void; total: number; children: ReactNode; title?: string }) {
  const closeRef = useRef<HTMLButtonElement>(null)
  const dialogRef = useRef<HTMLDivElement>(null)
  useFocusTrap(dialogRef, open)

  // Latest onClose without re-running the open effect: callers may pass a new function every render, which
  // would otherwise pull focus back to "Kapat" after each filter change.
  const onCloseRef = useRef(onClose)
  useEffect(() => {
    onCloseRef.current = onClose
  })

  useEffect(() => {
    if (!open) return
    const previous = document.activeElement as HTMLElement | null
    closeRef.current?.focus()
    const onKeyDown = (e: KeyboardEvent) => e.key === 'Escape' && onCloseRef.current()
    window.addEventListener('keydown', onKeyDown)
    document.body.style.overflow = 'hidden'
    return () => {
      window.removeEventListener('keydown', onKeyDown)
      document.body.style.overflow = ''
      previous?.focus() // back to the control that opened the sheet
    }
  }, [open])

  if (!open) return null
  // Portalled to <body> like `Dialog`: the route's page-in animation leaves a transform on <main>, which would otherwise
  // be this fixed overlay's containing block (sheet pushed below the viewport, scrim covering only the page).
  return createPortal(
    <div className="fixed inset-0 z-50 lg:hidden">
      <div aria-hidden className="absolute inset-0 animate-fade-in bg-black/60" onClick={onClose} />
      <div ref={dialogRef} role="dialog" aria-modal="true" aria-label={title} className="absolute inset-x-0 bottom-0 flex max-h-[88dvh] animate-rise-in flex-col rounded-t-[22px] border-t border-line-strong bg-sidebar shadow-lift">
        <div className="flex items-center justify-between px-5 pt-4 pb-2">
          <p className="text-[16px] font-semibold text-fg">{title}</p>
          <button ref={closeRef} type="button" onClick={onClose} aria-label="Kapat" className="grid size-9 place-items-center rounded-full text-fg-muted hover:bg-overlay-hover">
            <X aria-hidden className="size-5" />
          </button>
        </div>
        <div className="space-y-7 overflow-y-auto overscroll-contain px-5 pt-2 pb-6">{children}</div>
        <div className="border-t border-line px-5 py-4 pb-[max(1rem,env(safe-area-inset-bottom))]">
          <Button variant="primary" className="w-full" onClick={onClose}>
            {new Intl.NumberFormat('tr-TR').format(total)} sonucu göster
          </Button>
        </div>
      </div>
    </div>,
    document.body,
  )
}

export function SheetSection({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section>
      <p className="mb-3 text-[12px] font-medium tracking-[0.12em] text-fg-subtle uppercase">{title}</p>
      {children}
    </section>
  )
}
