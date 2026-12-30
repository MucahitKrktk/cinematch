import { Ellipsis, type LucideIcon } from 'lucide-react'
import { useEffect, useId, useLayoutEffect, useRef, useState } from 'react'
import { cn } from '@/shared/lib/cn'

export interface MenuItem {
  label: string
  Icon: LucideIcon
  onSelect: () => void
  /** A state that is on (e.g. "Bana göre"): said to assistive tech and drawn filled. */
  checked?: boolean
}

const EDGE = 12

/** The round "…" with a title's quieter actions. Closes on choice, outside press and Escape; the arrows move inside it. */
export function Menu({ label, items, className, align = 'end' }: { label: string; items: readonly MenuItem[]; className?: string; align?: 'start' | 'end' }) {
  const [open, setOpen] = useState(false)
  const root = useRef<HTMLDivElement>(null)
  const trigger = useRef<HTMLButtonElement>(null)
  const panel = useRef<HTMLDivElement>(null)
  const id = useId()

  // Near an edge of a narrow screen the menu moves over just enough to stay whole.
  useLayoutEffect(() => {
    const node = panel.current
    if (!open || !node || !root.current) return
    const anchor = root.current.getBoundingClientRect()
    const left = align === 'end' ? anchor.right - node.offsetWidth : anchor.left
    const kept = Math.max(EDGE, Math.min(left, document.documentElement.clientWidth - EDGE - node.offsetWidth))
    node.style.marginLeft = align === 'end' ? '0' : `${kept - left}px`
    node.style.marginRight = align === 'end' ? `${left - kept}px` : '0'
  }, [open, align])

  useEffect(() => {
    if (!open) return
    const entries = () => [...(root.current?.querySelectorAll<HTMLElement>('[role^="menuitem"]') ?? [])]
    entries()[0]?.focus()
    const onPointerDown = (event: PointerEvent) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false)
    }
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setOpen(false)
        trigger.current?.focus()
      } else if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
        event.preventDefault()
        const all = entries()
        const at = all.indexOf(document.activeElement as HTMLElement)
        all[(at + (event.key === 'ArrowDown' ? 1 : -1) + all.length) % all.length]?.focus()
      }
    }
    document.addEventListener('pointerdown', onPointerDown)
    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('pointerdown', onPointerDown)
      document.removeEventListener('keydown', onKeyDown)
    }
  }, [open])

  return (
    <div ref={root} className="relative">
      <button
        ref={trigger}
        type="button"
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={id}
        aria-label={label}
        onClick={() => setOpen((v) => !v)}
        className={cn('grid size-10 place-items-center rounded-full text-fg transition-colors duration-(--motion-fast) hover:bg-overlay-active', className)}
      >
        <Ellipsis aria-hidden className="size-5" />
      </button>
      {open && (
        <div
          ref={panel}
          id={id}
          role="menu"
          aria-label={label}
          className={cn(
            'absolute top-full z-40 mt-2 w-64 animate-rise-in rounded-[20px] bg-surface/90 p-1.5 shadow-[inset_0_0_0_1px_var(--line-strong),var(--shadow-lift)] backdrop-blur-2xl',
            align === 'end' ? 'right-0' : 'left-0',
          )}
        >
          {items.map(({ label: text, Icon, onSelect, checked }) => (
            <button
              key={text}
              type="button"
              role={checked === undefined ? 'menuitem' : 'menuitemcheckbox'}
              aria-checked={checked}
              onClick={() => {
                setOpen(false)
                trigger.current?.focus()
                onSelect()
              }}
              className="flex h-11 w-full items-center gap-3 rounded-[14px] px-3.5 text-left text-[15px] text-fg hover:bg-overlay-active focus-visible:bg-overlay-active focus-visible:outline-none"
            >
              <Icon aria-hidden className={cn('size-[18px]', checked && 'fill-current')} />
              <span className="flex-1">{text}</span>
              {checked && <span aria-hidden className="size-1.5 rounded-full bg-fg" />}
            </button>
          ))}
        </div>
      )}
    </div>
  )
}
