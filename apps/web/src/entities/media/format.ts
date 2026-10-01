import type { MediaSummary } from './model'

/** 169 → "2s 49dk", 45 → "45dk", 120 → "2s". */
export function formatRuntime(minutes: number | null | undefined): string | null {
  if (!minutes || minutes <= 0) return null
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  if (hours === 0) return `${rest}dk`
  return rest === 0 ? `${hours}s` : `${hours}s ${rest}dk`
}

/** Ratings are displayed with one decimal and a dot, matching the source conventions (e.g. "8.5"). */
export function formatRating(value: number): string {
  return value.toFixed(1)
}

/** Secondary line for cards: year · runtime (movies) or year · Dizi (TV). */
export function formatMediaMeta(media: Pick<MediaSummary, 'year' | 'runtimeMinutes' | 'type'>): string {
  const parts = [
    media.year?.toString(),
    media.type === 'TvShow' ? 'Dizi' : formatRuntime(media.runtimeMinutes),
  ].filter((part): part is string => Boolean(part))
  return parts.join(' · ')
}

export function formatGenres(genres: readonly string[], max = 3): string {
  return genres.slice(0, max).join(' · ')
}

export function formatMatch(percent: number): string {
  return `%${Math.round(percent)} eşleşme`
}
