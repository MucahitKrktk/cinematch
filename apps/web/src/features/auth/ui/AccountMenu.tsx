import { ChevronDown, LogOut, Settings, ShieldCheck, UserRound } from 'lucide-react'
import { useEffect, useId, useRef, useState } from 'react'
import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import type { User } from '../api/authApi'
import { initials } from '../model/initials'
import { useSignOut } from '../model/useSignOut'

const itemClass =
  'flex h-10 w-full items-center gap-3 rounded-lg px-3 text-left text-[14px] text-fg transition-colors duration-(--motion-fast) hover:bg-overlay-hover focus-visible:bg-overlay-hover focus-visible:outline-none'

export function AccountMenu({ user }: { user: User }) {
  const [open, setOpen] = useState(false)
  const rootRef = useRef<HTMLDivElement>(null)
  const buttonRef = useRef<HTMLButtonElement>(null)
  const menuId = useId()
  const signOut = useSignOut()

  useEffect(() => {
    if (!open) return
    rootRef.current?.querySelector<HTMLElement>('[role="menuitem"]')?.focus()
    const onPointerDown = (event: PointerEvent) => {
      if (!rootRef.current?.contains(event.target as Node)) setOpen(false)
    }
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return
      setOpen(false)
      buttonRef.current?.focus()
    }
    document.addEventListener('pointerdown', onPointerDown)
    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('pointerdown', onPointerDown)
      document.removeEventListener('keydown', onKeyDown)
    }
  }, [open])

  return (
    <div ref={rootRef} className="relative">
      <button
        ref={buttonRef}
        type="button"
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={menuId}
        onClick={() => setOpen((v) => !v)}
        className="flex items-center gap-3 rounded-full py-1 pr-1 pl-1 text-left transition-colors duration-(--motion-fast) hover:bg-overlay-hover sm:pr-2"
      >
        <span className="grid size-11 place-items-center rounded-full border border-line-strong bg-surface-raised text-[14px] font-semibold text-fg">
          {initials(user.displayName)}
        </span>
        <span className="hidden flex-col leading-tight sm:flex">
          <span className="text-[12px] text-fg-muted">Merhaba</span>
          <span className="max-w-[9rem] truncate text-[15px] font-semibold text-fg">{user.displayName}</span>
        </span>
        <ChevronDown
          aria-hidden
          className={cn('hidden size-4 text-fg-muted transition-transform duration-(--motion-fast) sm:block', open && 'rotate-180')}
        />
      </button>

      {open && (
        <div
          id={menuId}
          role="menu"
          aria-label="Hesap"
          className="absolute top-full right-0 z-40 mt-2 w-64 origin-top-right animate-rise-in rounded-card border border-line-strong bg-surface p-1.5 shadow-lift"
        >
          <div className="px-3 pt-2 pb-3">
            <p className="truncate text-[14px] font-semibold text-fg">{user.displayName}</p>
            <p className="truncate text-[12.5px] text-fg-muted">{user.email}</p>
          </div>
          <div className="my-1 h-px bg-line" />
          <Link role="menuitem" to={routes.profile} onClick={() => setOpen(false)} className={itemClass}>
            <UserRound aria-hidden className="size-4 text-fg-muted" /> Profil
          </Link>
          <Link role="menuitem" to={routes.settings} onClick={() => setOpen(false)} className={itemClass}>
            <Settings aria-hidden className="size-4 text-fg-muted" /> Ayarlar
          </Link>
          {user.isModerator && (
            <Link role="menuitem" to={routes.moderation} onClick={() => setOpen(false)} className={itemClass}>
              <ShieldCheck aria-hidden className="size-4 text-fg-muted" /> Moderasyon
            </Link>
          )}
          <button role="menuitem" type="button" onClick={() => void signOut()} className={itemClass}>
            <LogOut aria-hidden className="size-4 text-fg-muted" /> Çıkış yap
          </button>
        </div>
      )}
    </div>
  )
}
