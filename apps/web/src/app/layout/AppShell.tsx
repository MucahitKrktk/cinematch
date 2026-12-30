import { SignInPromptHost } from '@/features/auth/ui/SignInPrompt'
import { Outlet, ScrollRestoration, useLocation, useMatches } from 'react-router'
import { routeFlag } from '../routes/routeHandle'
import { SearchPaletteProvider } from '@/features/search/ui/SearchPaletteProvider'
import { SiteFooter } from './SiteFooter'
import { TabBar } from './TabBar'
import { TopBar } from './TopBar'

export function AppShell() {
  const { pathname } = useLocation()
  const matches = useMatches()
  const hideFooter = matches.some((m) => routeFlag(m, 'hideFooter'))
  const alwaysDark = matches.some((m) => routeFlag(m, 'alwaysDark'))
  // The page opens on artwork: what floats over it keeps light ink in both themes.
  const onArtwork = matches.some((m) => routeFlag(m, 'onArtwork'))

  return (
    <SearchPaletteProvider>
      <div className="min-h-dvh">
        <a
          href="#main"
          className="sr-only z-50 rounded-full bg-solid px-4 py-2 text-on-solid focus:not-sr-only focus:fixed focus:top-3 focus:left-3"
        >
          İçeriğe geç
        </a>

        <div data-theme={onArtwork ? 'dark' : undefined} className="contents">
          <TopBar />
        </div>
        <main id="main" key={pathname} className="animate-page-in">
          <Outlet />
        </main>
        {!hideFooter && <SiteFooter />}
        <div data-theme={alwaysDark ? 'dark' : undefined} className="contents">
          <TabBar variant="bottom" />
        </div>
        <SignInPromptHost />

        <ScrollRestoration />
      </div>
    </SearchPaletteProvider>
  )
}
