import { Bell, Menu } from 'lucide-react'
import { Link } from 'react-router'
import { SearchTrigger } from '@/features/search/ui/SearchTrigger'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { UserMenu } from './UserMenu'
import { useScrolled } from './useScrolled'

/** Transparent over the hero; gains a quiet glass surface once content scrolls beneath it. */
export function TopBar({ onOpenNav }: { onOpenNav: () => void }) {
  const scrolled = useScrolled()

  return (
    <header
      className={cn(
        'sticky top-0 z-30 flex h-(--topbar-h) items-center gap-3 border-b px-(--gutter) sm:gap-5',
        'transition-[background-color,border-color,backdrop-filter] duration-(--motion-base) ease-standard',
        scrolled
          ? 'border-line bg-canvas/80 backdrop-blur-xl'
          : 'border-transparent light:bg-canvas/85 light:backdrop-blur-xl',
      )}
    >
      <button
        type="button"
        onClick={onOpenNav}
        aria-label="Menüyü aç"
        className="-ml-2 grid size-10 shrink-0 place-items-center rounded-full text-fg hover:bg-overlay-hover lg:hidden"
      >
        <Menu aria-hidden className="size-5" />
      </button>

      <SearchTrigger className="min-w-0 flex-1" />

      <div className="ml-auto flex shrink-0 items-center gap-2 sm:gap-4">
        <Link
          to={routes.notifications}
          aria-label="Bildirimler"
          className="grid size-10 place-items-center rounded-full text-fg transition-colors duration-(--motion-fast) hover:bg-overlay-hover"
        >
          <Bell aria-hidden className="size-5" strokeWidth={1.75} />
        </Link>
        <UserMenu />
      </div>
    </header>
  )
}
