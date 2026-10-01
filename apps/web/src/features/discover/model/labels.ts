import type { MoodKey } from '@/entities/mood/moods'
import type { CatalogFilters, SortKey } from '@/features/catalog/model/filters'

/** Mirrors the API's mood → genre mapping so the UI can show exactly what a mood means. */
export const MOOD_GENRES: Record<MoodKey, string[]> = {
  calm: ['drama', 'family', 'animation', 'music'],
  thrilling: ['action', 'thriller', 'adventure'],
  thoughtful: ['drama', 'science-fiction', 'documentary', 'history'],
  fun: ['comedy', 'animation', 'family'],
  romantic: ['romance'],
  dark: ['crime', 'thriller', 'horror', 'mystery'],
}

const names = (type: 'language' | 'region') => {
  try {
    return new Intl.DisplayNames(['tr'], { type })
  } catch {
    return null
  }
}
const languageNames = names('language')
const regionNames = names('region')

export const languageLabel = (code: string) => {
  const name = languageNames?.of(code) ?? code
  return name.charAt(0).toLocaleUpperCase('tr') + name.slice(1)
}
export const countryLabel = (code: string) => regionNames?.of(code) ?? code

export const sortLabels: Record<SortKey, string> = {
  relevance: 'En alakalı',
  popular: 'Popüler',
  rating: 'En yüksek puan',
  newest: 'En yeni',
  match: 'Sana en uygun',
}

export function yearLabel(f: Pick<CatalogFilters, 'yearFrom' | 'yearTo'>) {
  if (f.yearFrom !== undefined && f.yearTo !== undefined) return f.yearFrom === f.yearTo ? `${f.yearFrom}` : `${f.yearFrom}–${f.yearTo}`
  if (f.yearFrom !== undefined) return `${f.yearFrom} ve sonrası`
  if (f.yearTo !== undefined) return `${f.yearTo} ve öncesi`
  return null
}

export function runtimeLabel(f: Pick<CatalogFilters, 'runtimeMin' | 'runtimeMax'>) {
  if (f.runtimeMin !== undefined && f.runtimeMax !== undefined) return `${f.runtimeMin}–${f.runtimeMax} dk`
  if (f.runtimeMax !== undefined) return `${f.runtimeMax} dk altı`
  if (f.runtimeMin !== undefined) return `${f.runtimeMin} dk üstü`
  return null
}
