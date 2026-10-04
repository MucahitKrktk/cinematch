export const libraryViews = ['watchlist', 'watched', 'favorites', 'liked'] as const
export type LibraryView = (typeof libraryViews)[number]
export type LibrarySort = 'recent' | 'rating' | 'year' | 'title' | 'match'

export const decades = {
  '2020': { label: '2020’ler', from: 2020, to: undefined },
  '2010': { label: '2010’lar', from: 2010, to: 2019 },
  '2000': { label: '2000’ler', from: 2000, to: 2009 },
  '1990': { label: '1990’lar', from: 1990, to: 1999 },
  classic: { label: 'Klasikler', from: undefined, to: 1989 },
} as const
export type DecadeKey = keyof typeof decades

export interface LibraryFilters {
  type?: 'movie' | 'tv'
  genre?: string
  decade?: DecadeKey
  q?: string
  sort?: LibrarySort
}

const sorts: LibrarySort[] = ['recent', 'rating', 'year', 'title', 'match']

export const isLibraryView = (value: string | undefined): value is LibraryView => libraryViews.some((v) => v === value)

/** Lenient URL → filters (invalid values dropped). */
export function parseLibraryFilters(params: URLSearchParams): LibraryFilters {
  const filters: LibraryFilters = {}
  const type = params.get('type')
  if (type === 'movie' || type === 'tv') filters.type = type
  const genre = params.get('genre')
  if (genre && /^[a-z0-9-]{1,64}$/.test(genre)) filters.genre = genre
  const decade = params.get('decade')
  if (decade && decade in decades) filters.decade = decade as DecadeKey
  const q = params.get('q')?.trim().slice(0, 100)
  if (q) filters.q = q
  const sort = sorts.find((s) => s === params.get('sort'))
  if (sort) filters.sort = sort
  return filters
}

export function toLibrarySearchParams(filters: LibraryFilters): URLSearchParams {
  const params = new URLSearchParams()
  if (filters.q) params.set('q', filters.q)
  if (filters.type) params.set('type', filters.type)
  if (filters.genre) params.set('genre', filters.genre)
  if (filters.decade) params.set('decade', filters.decade)
  if (filters.sort) params.set('sort', filters.sort)
  return params
}

const apiView: Record<LibraryView, string> = { watchlist: 'Watchlist', watched: 'Watched', favorites: 'Favorites', liked: 'Liked' }
const apiSort: Record<LibrarySort, string> = { recent: 'Recent', rating: 'Rating', year: 'Year', title: 'Title', match: 'Match' }

export function toLibraryApiQuery(view: LibraryView, filters: LibraryFilters, pageSize = 24): string {
  const params = new URLSearchParams({ view: apiView[view], pageSize: String(pageSize) })
  if (filters.type) params.set('type', filters.type === 'movie' ? 'Movie' : 'TvShow')
  if (filters.genre) params.append('genre', filters.genre)
  if (filters.decade) {
    const { from, to } = decades[filters.decade]
    if (from !== undefined) params.set('yearFrom', String(from))
    if (to !== undefined) params.set('yearTo', String(to))
  }
  if (filters.q) params.set('q', filters.q)
  if (filters.sort) params.set('sort', apiSort[filters.sort])
  return params.toString()
}

/** Whether an item still belongs to the view after a state change (e.g. removed from the watchlist). */
export function belongsToView(view: LibraryView, state: { inWatchlist: boolean; isWatched: boolean; isFavorite: boolean; reaction: string }) {
  switch (view) {
    case 'watchlist':
      return state.inWatchlist
    case 'watched':
      return state.isWatched
    case 'favorites':
      return state.isFavorite
    case 'liked':
      return state.reaction === 'Like'
  }
}

const rtf = new Intl.RelativeTimeFormat('tr', { numeric: 'auto' })
const dateFormat = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' })

/** "bugün", "3 gün önce", or a date after a month — used as "… izleme listene eklendi". */
export function addedLabel(iso: string | null, now = new Date()): string | null {
  if (!iso) return null
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return null
  const days = Math.floor((now.getTime() - date.getTime()) / 86_400_000)
  return days < 30 ? rtf.format(-Math.max(0, days), 'day') : dateFormat.format(date)
}

export const viewCopy: Record<LibraryView, { title: string; emphasis: string; added: string }> = {
  watchlist: { title: 'İzleme ', emphasis: 'listem', added: 'izleme listene eklendi' },
  watched: { title: 'İzle', emphasis: 'diklerim', added: 'izledin' },
  favorites: { title: 'Favori', emphasis: 'lerim', added: 'favorilerine eklendi' },
  liked: { title: 'Beğen', emphasis: 'diklerim', added: 'beğendin' },
}
