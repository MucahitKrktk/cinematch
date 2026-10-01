import type { TypeFilter } from '@/features/catalog/model/filters'
import { liveSearchParams } from '@/shared/lib/liveSearchParams'
import type { TrendApiQuery, TrendItem } from '../api/trendsApi'

/**
 * Trends screen state lives in the URL (`?window=day&type=movie`), like Discover: shareable, back/forward work.
 * Defaults (this week, everything) are left out of the URL.
 */
export type TrendWindowKey = 'day' | 'week'

export interface TrendChoices {
  window: TrendWindowKey
  type: TypeFilter
}

export const defaultChoices: TrendChoices = { window: 'week', type: 'all' }

export const windowOptions: readonly { value: TrendWindowKey; label: string }[] = [
  { value: 'day', label: 'Bugün' },
  { value: 'week', label: 'Bu Hafta' },
]

export const typeOptions: readonly { value: TypeFilter; label: string }[] = [
  { value: 'all', label: 'Genel' },
  { value: 'movie', label: 'Filmler' },
  { value: 'tv', label: 'Diziler' },
]

export function parseChoices(params: URLSearchParams): TrendChoices {
  const window = windowOptions.find((o) => o.value === params.get('window'))?.value ?? defaultChoices.window
  const type = typeOptions.find((o) => o.value === params.get('type'))?.value ?? defaultChoices.type
  return { window, type }
}

export function toSearchParams(choices: TrendChoices): URLSearchParams {
  const params = new URLSearchParams()
  if (choices.window !== defaultChoices.window) params.set('window', choices.window)
  if (choices.type !== defaultChoices.type) params.set('type', choices.type)
  return params
}

/** The URL after a choice, built on the live URL so two quick taps (Bugün, then Diziler) both stick. */
export function withChoice(patch: Partial<TrendChoices>, current: URLSearchParams = liveSearchParams()): URLSearchParams {
  return toSearchParams({ ...parseChoices(current), ...patch })
}

export function toApiQuery({ window, type }: TrendChoices): TrendApiQuery {
  return { window: window === 'day' ? 'Day' : 'Week', type: type === 'movie' ? 'Movie' : type === 'tv' ? 'TvShow' : 'All' }
}

/** The editorial top of the list: the first three ranks get the featured treatment, the rest continue as rows. */
export function splitFeatured(items: readonly TrendItem[]): { featured: TrendItem[]; rest: TrendItem[] } {
  return { featured: items.filter((i) => i.rank <= 3), rest: items.filter((i) => i.rank > 3) }
}

/** "2024 · Film · Dram · Gerilim" — year, kind and up to two genres. */
export function trendMeta(media: TrendItem['media'], genres = 2): string {
  return [media.year?.toString(), media.type === 'TvShow' ? 'Dizi' : 'Film', ...media.genres.slice(0, genres)]
    .filter((part): part is string => Boolean(part))
    .join(' · ')
}

export function sourceLabel(source: string): string {
  return source === 'tmdb' ? 'TMDB' : source === 'development' ? 'Geliştirme kataloğu' : source.toUpperCase()
}

/** When the list was imported ("3 saat önce"). */
export { timeAgo as updatedAgo } from '@/shared/lib/relativeTime'

export function headline(window: TrendWindowKey): string {
  return window === 'day' ? 'bugün konuşulanlar' : 'bu hafta yükselenler'
}
