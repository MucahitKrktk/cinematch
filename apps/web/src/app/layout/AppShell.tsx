import { SignInPromptHost } from '@/features/auth/ui/SignInPrompt'
import { useCallback, useState } from 'react'
import { Outlet, ScrollRestoration, useLocation, useMatches } from 'react-router'
import { routeFlag } from '../routes/routeHandle'
import { MobileNav } from './MobileNav'
import { SearchPaletteProvider } from '@/features/search/ui/SearchPaletteProvider'
import { SidebarContent } from './SidebarContent'
import { SiteFooter } from './SiteFooter'
import { TopBar } from './TopBar'

export function AppShell() {
  const { pathname } = useLocation()
  const [navOpen, setNavOpen] = useState(false)
  const openNav = useCallback(() => setNavOpen(true), [])
  const closeNav = useCallback(() => setNavOpen(false), [])
  const hideFooter = useMatches().some((m) => routeFlag(m, 'hideFooter'))

  return (
    <SearchPaletteProvider>
      <div className="min-h-dvh lg:grid lg:grid-cols-[var(--sidebar-w)_minmax(0,1fr)]">
        <a
          href="#main"
          className="sr-only z-50 rounded-full bg-cream px-4 py-2 text-cream-fg focus:not-sr-only focus:fixed focus:top-3 focus:left-3"
        >
          İçeriğe geç
        </a>

        <aside aria-label="Kenar çubuğu" className="sticky top-0 hidden h-dvh border-r border-line bg-sidebar lg:block">
          <SidebarContent />
        </aside>
        <MobileNav open={navOpen} onClose={closeNav} />

        <div className="min-w-0">
          <TopBar onOpenNav={openNav} />
          <main id="main" key={pathname} className="animate-page-in">
            <Outlet />
          </main>
          {!hideFooter && <SiteFooter />}
          <SignInPromptHost />
        </div>

        <ScrollRestoration />
      </div>
    </SearchPaletteProvider>
  )
}
