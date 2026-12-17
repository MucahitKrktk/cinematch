import { useSession } from '@/features/auth/model/useSession'
import { NavLink, Link, useMatches } from 'react-router'
import { ThemeToggle } from '@/features/theme/ThemeToggle'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { Logo } from '@/shared/ui/Logo'
import { routeQuote } from '../routes/routeHandle'
import { libraryNav, primaryNav, type NavItem } from './navigation'

function NavList({ items, onNavigate }: { items: readonly NavItem[]; onNavigate: (() => void) | undefined }) {
  const guest = useSession().status !== 'authenticated'
  return (
    <ul className="flex flex-col gap-0.5">
      {items.map(({ label, to, icon: Icon, fillWhenActive, requiresAuth }) => (
        <li key={to}>
          <NavLink
            to={to}
            end={to === routes.home}
            onClick={onNavigate}
            className={({ isActive }) =>
              cn(
                'relative flex h-11 items-center gap-3 rounded-[10px] px-3 text-[14.5px] transition-colors duration-(--motion-fast) ease-standard',
                // A short cream rule marks the current page (not colour alone: weight and background change too).
                "before:absolute before:top-1/2 before:left-0 before:h-4 before:w-[2px] before:-translate-y-1/2 before:rounded-full before:bg-cream before:transition-opacity before:duration-(--motion-base) light:before:bg-emphasis",
                isActive ? 'before:opacity-100' : 'before:opacity-0',
                isActive ? 'bg-overlay-active font-medium text-fg' : 'text-fg/80 hover:bg-overlay-hover hover:text-fg',
              )
            }
          >
            {({ isActive }) => (
              <>
                <Icon aria-hidden className={cn('size-[18px] shrink-0', isActive && fillWhenActive && 'fill-current')} strokeWidth={1.75} />
                {label}
                {/* Guests may browse everything in the menu; a members-only page explains itself when opened. */}
                {guest && requiresAuth && <span className="sr-only"> (hesap gerekli)</span>}
              </>
            )}
          </NavLink>
        </li>
      ))}
    </ul>
  )
}

/** Sidebar body, shared by the desktop rail and the mobile drawer. */
const DEFAULT_QUOTE = 'Filmler, hayatın daha güzel bir versiyonunu yaşamamızı sağlar.'

export function SidebarContent({ onNavigate }: { onNavigate?: () => void }) {
  const quote = useMatches().map(routeQuote).filter(Boolean).at(-1) ?? DEFAULT_QUOTE

  return (
    <div className="flex h-full flex-col overflow-y-auto px-3 pt-6 pb-5">
      <Link to={routes.home} onClick={onNavigate} aria-label="CineMatch ana sayfa" className="self-start rounded-md px-2.5">
        <Logo />
      </Link>

      <nav aria-label="Ana menü" className="mt-8 flex-1">
        <NavList items={primaryNav} onNavigate={onNavigate} />
        <p className="mt-8 mb-2 px-3 text-[11px] font-medium tracking-[0.18em] text-fg-subtle uppercase">Kütüphanem</p>
        <NavList items={libraryNav} onNavigate={onNavigate} />
      </nav>

      <p className="mx-2.5 mt-8 mb-8 max-w-[10rem] font-display text-[15px] leading-snug text-fg-muted italic">
        “{quote}”
      </p>

      <div className="flex items-center justify-between gap-2 px-1.5">
        <ThemeToggle />
      </div>
    </div>
  )
}
