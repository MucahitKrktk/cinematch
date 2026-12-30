import type { ComponentType, SVGProps } from 'react'
import { Bookmark, Compass, House, UserRound } from 'lucide-react'
import { routes } from '@/shared/config/routes'
import { SwipeIcon } from '@/shared/ui/SwipeIcon'

export interface NavItem {
  label: string
  to: string
  icon: ComponentType<SVGProps<SVGSVGElement>>
  /** Path prefixes that belong to this place; the bar marks it while any of them is open. */
  covers: readonly string[]
  /** Personal pages: a guest sees what they are for. */
  requiresAuth?: boolean
}

/** The four places of the bar. Keşfet is the fifth: a word on wide screens, the round search button on phones. */
export const tabs: readonly NavItem[] = [
  { label: 'Ana Sayfa', to: routes.home, icon: House, covers: ['/tonight'] },
  { label: 'Kaydır', to: routes.swipe, icon: SwipeIcon, covers: ['/swipe'], requiresAuth: true },
  { label: 'Filmlerim', to: routes.watchlist, icon: Bookmark, covers: ['/library', '/lists'], requiresAuth: true },
  { label: 'Profil', to: routes.profile, icon: UserRound, covers: ['/profile', '/settings', '/following', '/users', '/notifications'], requiresAuth: true },
]

export const discoverTab: NavItem = { label: 'Keşfet', to: routes.discover, icon: Compass, covers: ['/discover', '/search', '/trends', '/kisi'] }

export function isActive({ to, covers }: NavItem, pathname: string): boolean {
  return pathname === to || covers.some((prefix) => pathname === prefix || pathname.startsWith(`${prefix}/`))
}
