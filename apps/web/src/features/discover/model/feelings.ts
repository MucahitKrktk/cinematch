import { emptyFilters, parseFilters, toSearchParams, type CatalogFilters } from '@/features/catalog/model/filters'

/** "Canın ne çekiyor?": feelings instead of categories; each one is a plain any-of genre filter on the catalogue. */
export interface Feeling {
  key: string
  name: string
  filters: CatalogFilters
}

const feeling = (key: string, name: string, filters: Partial<CatalogFilters>): Feeling => ({ key, name, filters: { ...emptyFilters, ...filters } })

export const feelings: readonly Feeling[] = [
  feeling('tuhaf', 'Tuhaf', { genres: ['mystery', 'fantasy'], collection: 'hidden-gems', sort: 'rating' }),
  feeling('nefes-kesen', 'Nefes kesen', { genres: ['thriller', 'action'] }),
  feeling('asik-eden', 'Âşık eden', { genres: ['romance'] }),
  feeling('kaybolmalik', 'Kaybolmalık', { genres: ['science-fiction', 'fantasy', 'adventure'] }),
  feeling('karanlik', 'Karanlık', { genres: ['crime', 'horror', 'mystery'] }),
]

/** Address of a feeling. The filters are written out, so the link works like any other filtered catalogue. */
export function feelingHref({ key, filters }: Feeling): string {
  const params = toSearchParams(filters)
  params.set('feel', key)
  return `/discover?${params}`
}

const sameGenres = (a: readonly string[], b: readonly string[]) => a.length === b.length && a.every((g) => b.includes(g))

/** The feeling an address names, as long as its genres are still the ones being shown. */
export function feelingOf(params: URLSearchParams): Feeling | undefined {
  const found = feelings.find((f) => f.key === params.get('feel'))
  return found && sameGenres(parseFilters(params).genres, found.filters.genres) ? found : undefined
}

/**
 * Keeps the reader on the catalogue while filters change: the feeling's name stays for as long as its genres do, and an
 * address without any filter says `browse=all` (bare /discover is the page of feelings).
 */
export function catalogueParams(next: URLSearchParams, current: URLSearchParams): URLSearchParams {
  const params = new URLSearchParams(next)
  const feel = current.get('feel')
  if (feel) {
    params.set('feel', feel)
    if (!feelingOf(params)) params.delete('feel')
  }
  if (params.size === 0) params.set('browse', 'all')
  return params
}
