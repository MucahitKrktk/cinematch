import { Search } from 'lucide-react'
import { Link } from 'react-router'
import { NotificationBell } from '@/features/notifications/NotificationBell'
import { useSearchPalette } from '@/features/search/model/searchPalette'
import { routes } from '@/shared/config/routes'
import { Logo } from '@/shared/ui/Logo'
import { TabBar } from './TabBar'
import { UserMenu } from './UserMenu'

const isMac = typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform)

/**
 * No bar of its own: the name, the places and the account float over the page. On wide screens it stays while the page
 * scrolls; on a phone it scrolls away, because the places are at the bottom.
 */
export function TopBar() {
  const palette = useSearchPalette()

  return (
    <header className="pointer-events-none relative top-0 z-40 grid h-(--topbar-h) grid-cols-[1fr_auto] items-center gap-4 px-(--gutter) lg:sticky lg:grid-cols-[1fr_auto_1fr] [&>*]:pointer-events-auto">
      <Link to={routes.home} aria-label="CineMatch ana sayfa" className="justify-self-start rounded-full lg:glass-bar lg:px-5 lg:py-3.5">
        <Logo withTagline={false} />
      </Link>

      <div className="hidden items-center gap-2.5 lg:flex">
        <TabBar variant="top" />
        <button
          type="button"
          onClick={() => palette.open()}
          aria-label="Ara"
          aria-haspopup="dialog"
          aria-keyshortcuts={isMac ? 'Meta+K' : 'Control+K'}
          title={`Ara (${isMac ? '⌘' : 'Ctrl+'}K)`}
          className="glass-bar grid size-13 place-items-center rounded-full text-fg transition-transform duration-(--motion-fast) ease-standard active:scale-95"
        >
          <Search aria-hidden className="size-5" strokeWidth={2.2} />
        </button>
      </div>

      <div className="flex shrink-0 items-center gap-1 justify-self-end lg:glass-bar lg:rounded-full lg:p-1">
        <NotificationBell />
        <UserMenu />
      </div>
    </header>
  )
}
