import { moods, type MoodKey } from '@/entities/mood/moods'
import { liveSearchParams } from '@/shared/lib/liveSearchParams'

export type TypeFilter = 'all' | 'movie' | 'tv'
export type SortKey = 'relevance' | 'popular' | 'rating' | 'newest' | 'match'
export const collectionKeys = ['trending', 'top-rated', 'new', 'hidden-gems', 'short', 'for-you'] as const
export type CollectionKey = (typeof collectionKeys)[number]

/** Discover/Search state. The URL is the source of truth; this is its parsed form. */
export interface CatalogFilters {
  q?: string
  type: TypeFilter
  genres: string[]
  mood?: MoodKey
  yearFrom?: number
  yearTo?: number
  rating?: number
  runtimeMin?: number
  runtimeMax?: number
  lang?: string
  country?: string
  person?: string
  collection?: CollectionKey
  sort?: SortKey
}

export const emptyFilters: CatalogFilters = { type: 'all', genres: [] }

/** A change to apply; `undefined` removes a filter. */
export type FilterPatch = { [K in keyof CatalogFilters]?: CatalogFilters[K] | undefined }

export function applyPatch(filters: CatalogFilters, patch: FilterPatch): CatalogFilters {
  return { ...filters, ...patch } as CatalogFilters
}

/** The URL after a filter change, built on the live URL so quick successive changes all stick (see `liveSearchParams`). */
export function patchedSearchParams(patch: FilterPatch, current: URLSearchParams = liveSearchParams()): URLSearchParams {
  return toSearchParams(applyPatch(parseFilters(current), patch))
}

const MIN_YEAR = 1870
const maxYear = () => new Date().getUTCFullYear() + 5
const sortKeys: SortKey[] = ['relevance', 'popular', 'rating', 'newest', 'match']
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

function int(value: string | null, min: number, max: number): number | undefined {
  if (value === null || !/^\d+$/.test(value)) return undefined
  const n = Number(value)
  return n >= min && n <= max ? n : undefined
}

function decimal(value: string | null, min: number, max: number): number | undefined {
  if (value === null || !/^\d+(\.\d+)?$/.test(value)) return undefined
  const n = Number(value)
  return n >= min && n <= max ? n : undefined
}

/** Lenient: anything invalid in a shared/old link is dropped instead of breaking the page. */
export function parseFilters(params: URLSearchParams): CatalogFilters {
  const filters: CatalogFilters = { type: 'all', genres: [] }
  const set = <K extends keyof CatalogFilters>(key: K, value: CatalogFilters[K] | undefined) => {
    if (value !== undefined) filters[key] = value
  }

  const q = params.get('q')?.trim().slice(0, 100)
  set('q', q || undefined)
  const type = params.get('type')
  set('type', type === 'movie' || type === 'tv' ? type : 'all')
  filters.genres = [...new Set(params.getAll('genre').filter((g) => /^[a-z0-9-]{1,64}$/.test(g)))].slice(0, 5)
  const mood = params.get('mood')
  set('mood', moods.find((m) => m.key === mood)?.key)
  let yearFrom = int(params.get('yearFrom'), MIN_YEAR, maxYear())
  let yearTo = int(params.get('yearTo'), MIN_YEAR, maxYear())
  if (yearFrom !== undefined && yearTo !== undefined && yearFrom > yearTo) [yearFrom, yearTo] = [yearTo, yearFrom]
  set('yearFrom', yearFrom)
  set('yearTo', yearTo)
  set('rating', decimal(params.get('rating'), 0, 10))
  let runtimeMin = int(params.get('runtimeMin'), 0, 1000)
  let runtimeMax = int(params.get('runtimeMax'), 1, 1000)
  if (runtimeMin !== undefined && runtimeMax !== undefined && runtimeMin > runtimeMax) [runtimeMin, runtimeMax] = [runtimeMax, runtimeMin]
  set('runtimeMin', runtimeMin)
  set('runtimeMax', runtimeMax)
  const lang = params.get('lang')?.toLowerCase()
  set('lang', lang && /^[a-z]{2}$/.test(lang) ? lang : undefined)
  const country = params.get('country')?.toUpperCase()
  set('country', country && /^[A-Z]{2}$/.test(country) ? country : undefined)
  const person = params.get('person')
  set('person', person && uuid.test(person) ? person : undefined)
  const collection = params.get('collection')
  set('collection', collectionKeys.find((c) => c === collection))
  const sort = params.get('sort')
  set('sort', sortKeys.find((s) => s === sort))
  return filters
}

/** Canonical, shareable URL form (defaults omitted). */
export function toSearchParams(filters: CatalogFilters): URLSearchParams {
  const params = new URLSearchParams()
  if (filters.q) params.set('q', filters.q)
  if (filters.type !== 'all') params.set('type', filters.type)
  filters.genres.forEach((g) => params.append('genre', g))
  if (filters.mood) params.set('mood', filters.mood)
  if (filters.yearFrom !== undefined) params.set('yearFrom', String(filters.yearFrom))
  if (filters.yearTo !== undefined) params.set('yearTo', String(filters.yearTo))
  if (filters.rating !== undefined) params.set('rating', String(filters.rating))
  if (filters.runtimeMin !== undefined) params.set('runtimeMin', String(filters.runtimeMin))
  if (filters.runtimeMax !== undefined) params.set('runtimeMax', String(filters.runtimeMax))
  if (filters.lang) params.set('lang', filters.lang)
  if (filters.country) params.set('country', filters.country)
  if (filters.person) params.set('person', filters.person)
  if (filters.collection) params.set('collection', filters.collection)
  if (filters.sort) params.set('sort', filters.sort)
  return params
}

const apiSort: Record<SortKey, string> = { relevance: 'Relevance', popular: 'Popularity', rating: 'Rating', newest: 'Newest', match: 'Match' }

/** The UI sort key for the sort the API reports it actually applied. */
export const sortKeyFromApi = (sort: string | undefined): SortKey | undefined =>
  (Object.keys(apiSort) as SortKey[]).find((key) => apiSort[key] === sort)

/**
 * API query string. Personal sort is only requested for signed-in users; guests asking for it
 * (e.g. via a shared link) get the default order instead of an imitation.
 */
export function toApiQuery(filters: CatalogFilters, signedIn: boolean, pageSize = 24): string {
  const params = new URLSearchParams({ pageSize: String(pageSize) })
  if (filters.q) params.set('q', filters.q)
  if (filters.type !== 'all') params.set('type', filters.type === 'movie' ? 'Movie' : 'TvShow')
  filters.genres.forEach((g) => params.append('genre', g))
  if (filters.mood) params.set('mood', filters.mood)
  if (filters.yearFrom !== undefined) params.set('yearFrom', String(filters.yearFrom))
  if (filters.yearTo !== undefined) params.set('yearTo', String(filters.yearTo))
  if (filters.rating !== undefined) params.set('rating', String(filters.rating))
  if (filters.runtimeMin !== undefined) params.set('runtimeMin', String(filters.runtimeMin))
  if (filters.runtimeMax !== undefined) params.set('runtimeMax', String(filters.runtimeMax))
  if (filters.lang) params.set('lang', filters.lang)
  if (filters.country) params.set('country', filters.country)
  if (filters.person) params.set('person', filters.person)
  const collection = filters.collection === 'for-you' && !signedIn ? undefined : filters.collection
  if (collection) params.set('collection', collection)
  const sort = filters.sort === 'match' && !signedIn ? undefined : filters.sort === 'relevance' && !filters.q ? undefined : filters.sort
  if (sort) params.set('sort', apiSort[sort])
  return params.toString()
}

/** Number of refinements beyond type/sort, for the mobile "Filtreler (n)" button. */
export function activeFilterCount(f: CatalogFilters): number {
  return (
    f.genres.length +
    [f.mood, f.yearFrom ?? f.yearTo, f.rating, f.runtimeMin ?? f.runtimeMax, f.lang, f.country, f.person].filter((v) => v !== undefined).length
  )
}
