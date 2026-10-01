import {
  CircleCheck,
  Compass,
  Flame,
  Heart,
  House,
  ListVideo,
  SquarePlay,
  TrendingUp,
  UserRoundCheck,
  type LucideIcon,
} from 'lucide-react'
import { routes } from '@/shared/config/routes'

export interface NavItem {
  label: string
  to: string
  icon: LucideIcon
  /** Solid icon when active (only for glyphs that read well filled). */
  fillWhenActive?: boolean
  /** Personal pages: guests are sent to login. */
  requiresAuth?: boolean
}

export const primaryNav: readonly NavItem[] = [
  { label: 'Ana Sayfa', to: routes.home, icon: House, fillWhenActive: true },
  { label: 'Keşfet', to: routes.discover, icon: Compass },
  { label: 'Film Swipe', to: routes.swipe, icon: Flame, fillWhenActive: true, requiresAuth: true },
  { label: 'Trendler', to: routes.trends, icon: TrendingUp },
  { label: 'Listelerim', to: routes.lists, icon: ListVideo, requiresAuth: true },
  { label: 'Takip Ettiklerim', to: routes.following, icon: UserRoundCheck, requiresAuth: true },
]

export const libraryNav: readonly NavItem[] = [
  { label: 'İzlediklerim', to: routes.watched, icon: CircleCheck, requiresAuth: true },
  { label: 'İzleyeceklerim', to: routes.watchlist, icon: SquarePlay, requiresAuth: true },
  { label: 'Favorilerim', to: routes.favorites, icon: Heart, fillWhenActive: true, requiresAuth: true },
]
