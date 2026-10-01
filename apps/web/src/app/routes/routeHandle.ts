import type { UIMatch } from 'react-router'

export interface RouteHandle {
  title: string
  /** Editorial line shown at the bottom of the sidebar for this page. */
  quote?: string
  /** The page sets its own document title/meta (e.g. Movie Detail). */
  managesDocumentMeta?: boolean
  /** Full-viewport pages (Swipe) omit the global footer. */
  hideFooter?: boolean
}

export function routeQuote(match: UIMatch): string | undefined {
  return (match.handle as Partial<RouteHandle> | undefined)?.quote
}

export const routeFlag = (match: UIMatch, flag: 'managesDocumentMeta' | 'hideFooter') =>
  Boolean((match.handle as Partial<RouteHandle> | undefined)?.[flag])

export function routeTitle(match: UIMatch): string | undefined {
  const handle = match.handle as Partial<RouteHandle> | undefined
  return handle?.title
}
