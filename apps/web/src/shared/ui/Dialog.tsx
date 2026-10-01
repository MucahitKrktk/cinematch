import { X } from 'lucide-react'
import { useEffect, useId, useRef, type ReactNode, type RefObject } from 'react'
import { createPortal } from 'react-dom'
import { useFocusTrap } from '@/shared/lib/useFocusTrap'

interface DialogProps {
  open: boolean
  onClose: () => void
  title: string
  description?: ReactNode
  children: ReactNode
  /** Focused on open (e.g. the first field); otherwise the close button. */
  initialFocus?: RefObject<HTMLElement | null>
}

/**
 * Modal for short tasks (create/edit a list, pick lists, confirm a delete): centred panel from `sm`, bottom sheet on
 * phones. Focus moves in, Tab stays inside, Esc/scrim close, and focus returns to the control that opened it.
 */
export function Dialog({ open, onClose, title, description, children, initialFocus }: DialogProps) {
  const titleId = useId()
  const descriptionId = useId()
  const panelRef = useRef<HTMLDivElement>(null)
  const closeRef = useRef<HTMLButtonElement>(null)
  useFocusTrap(panelRef, open)

  const onCloseRef = useRef(onClose)
  useEffect(() => {
    onCloseRef.current = onClose
  })

  useEffect(() => {
    if (!open) return
    const previous = document.activeElement as HTMLElement | null
    ;(initialFocus?.current ?? closeRef.current)?.focus()
    const onKeyDown = (e: KeyboardEvent) => e.key === 'Escape' && onCloseRef.current()
    window.addEventListener('keydown', onKeyDown)
    const overflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => {
      window.removeEventListener('keydown', onKeyDown)
      document.body.style.overflow = overflow
      previous?.focus()
    }
  }, [open, initialFocus])

  if (!open) return null
  // Portalled to <body>: route content animates with a transform, which would otherwise become the containing block
  // of this fixed overlay (a sheet stuck mid-page, a scrim that misses the sidebar).
  return createPortal(
    <div className="fixed inset-0 z-50 flex items-end justify-center sm:items-center sm:p-6">
      <div aria-hidden className="absolute inset-0 animate-fade-in bg-black/60 backdrop-blur-[2px]" onClick={onClose} />
      <div
        ref={panelRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        aria-describedby={description ? descriptionId : undefined}
        className="relative flex max-h-[88dvh] w-full animate-rise-in flex-col rounded-t-[22px] border-t border-line-strong bg-sidebar shadow-lift sm:max-w-[30rem] sm:rounded-[18px] sm:border"
      >
        <div className="flex items-start justify-between gap-4 px-5 pt-5 sm:px-6 sm:pt-6">
          <div className="min-w-0">
            <h2 id={titleId} className="font-display text-[1.65rem] leading-tight font-semibold text-fg">{title}</h2>
            {description && <p id={descriptionId} className="mt-1 text-[13.5px] text-fg-muted">{description}</p>}
          </div>
          <button ref={closeRef} type="button" onClick={onClose} aria-label="Kapat" className="-mt-1 -mr-2 grid size-9 shrink-0 place-items-center rounded-full text-fg-muted hover:bg-overlay-hover hover:text-fg">
            <X aria-hidden className="size-5" />
          </button>
        </div>
        <div className="overflow-y-auto overscroll-contain px-5 pt-4 pb-[max(1.25rem,env(safe-area-inset-bottom))] sm:px-6 sm:pb-6">{children}</div>
      </div>
    </div>,
    document.body,
  )
}
