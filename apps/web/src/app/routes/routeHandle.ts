import type { UIMatch } from 'react-router'

export interface RouteHandle {
  title: string
  /** The page sets its own document title/meta (e.g. Movie Detail). */
  managesDocumentMeta?: boolean
  /** Full-viewport pages (Swipe) omit the global footer. */
  hideFooter?: boolean
  /** The page opens on full-bleed artwork, so the floating bar uses light ink in the light theme too. */
  onArtwork?: boolean
  /** The whole page is dark in both themes (Swipe, "Bu akşam"), so the bar at the bottom is too. */
  alwaysDark?: boolean
}

export const routeFlag = (match: UIMatch, flag: 'managesDocumentMeta' | 'hideFooter' | 'onArtwork' | 'alwaysDark') =>
  Boolean((match.handle as Partial<RouteHandle> | undefined)?.[flag])

export function routeTitle(match: UIMatch): string | undefined {
  const handle = match.handle as Partial<RouteHandle> | undefined
  return handle?.title
}
