import { Search } from 'lucide-react'
import { Link, useLocation } from 'react-router'
import { useSession } from '@/features/auth/model/useSession'
import { useSearchPalette } from '@/features/search/model/searchPalette'
import { cn } from '@/shared/lib/cn'
import { discoverTab, isActive, tabs, type NavItem } from './navigation'

const roundButton =
  'glass-bar grid size-[62px] shrink-0 place-items-center rounded-full text-fg transition-transform duration-(--motion-fast) ease-standard active:scale-95'

/** The app's one navigation: a glass capsule with the places, and a round search button beside it. */
export function TabBar({ variant }: { variant: 'top' | 'bottom' }) {
  const { pathname } = useLocation()
  const guest = useSession().status !== 'authenticated'
  const palette = useSearchPalette()
  const discovering = isActive(discoverTab, pathname)

  if (variant === 'top') {
    const items = [tabs[0], discoverTab, ...tabs.slice(1)].filter((t) => t !== undefined)
    return (
      <nav aria-label="Ana menü" className="glass-bar flex h-13 items-center rounded-full p-1">
        {items.map((item) => (
          <TabLink key={item.to} item={item} active={isActive(item, pathname)} guest={guest} className="h-11 px-5 text-[15px]">
            {item.label}
          </TabLink>
        ))}
      </nav>
    )
  }

  return (
    <div className="pointer-events-none fixed inset-x-0 bottom-0 z-40 flex justify-center gap-2.5 px-4 pb-[max(0.875rem,env(safe-area-inset-bottom))] lg:hidden [&>*]:pointer-events-auto">
      <nav aria-label="Ana menü" className="glass-bar flex h-[62px] min-w-0 max-w-[19rem] flex-1 items-center rounded-full p-1">
        {tabs.map((item) => {
          const active = isActive(item, pathname)
          return (
            <TabLink key={item.to} item={item} active={active} guest={guest} className="h-[54px] min-w-0 flex-1 flex-col gap-1 text-[10.5px]">
              <item.icon aria-hidden className={cn('size-[22px]', active && 'fill-current')} strokeWidth={1.75} />
              {item.label}
            </TabLink>
          )
        })}
      </nav>
      {/* The magnifier opens Keşfet; there it opens the search itself. */}
      {discovering ? (
        <button type="button" onClick={() => palette.open()} aria-haspopup="dialog" aria-label="Ara" className={roundButton}>
          <Search aria-hidden className="size-6" strokeWidth={2.2} />
        </button>
      ) : (
        <Link to={discoverTab.to} aria-label="Keşfet ve ara" className={roundButton}>
          <Search aria-hidden className="size-6" strokeWidth={2} />
        </Link>
      )}
    </div>
  )
}

function TabLink({ item, active, guest, className, children }: { item: NavItem; active: boolean; guest: boolean; className: string; children: React.ReactNode }) {
  return (
    <Link
      to={item.to}
      aria-current={active ? 'page' : undefined}
      className={cn(
        'flex items-center justify-center rounded-full font-semibold whitespace-nowrap transition-colors duration-(--motion-fast) ease-standard',
        active ? 'bg-overlay-active text-fg shadow-[inset_0_0_0_1px_var(--glass-edge),inset_0_1px_1px_var(--glass-shine)]' : 'text-fg/85 hover:text-fg',
        className,
      )}
    >
      {children}
      {guest && item.requiresAuth && <span className="sr-only"> (hesap gerekli)</span>}
    </Link>
  )
}
