import type { MediaType } from '@/entities/media/model'
import type { Credit } from '../api/mediaDetailApi'

const regionNames = typeof Intl.DisplayNames === 'function' ? new Intl.DisplayNames(['tr'], { type: 'region' }) : null
const languageNames = typeof Intl.DisplayNames === 'function' ? new Intl.DisplayNames(['tr'], { type: 'language' }) : null

const safe = (names: Intl.DisplayNames | null, code: string) => {
  try {
    return names?.of(code) ?? code
  } catch {
    return code
  }
}

export const countryNames = (codes: readonly string[]) => codes.map((c) => safe(regionNames, c.toUpperCase()))

export const languageName = (code: string | null) => (code ? capitalize(safe(languageNames, code)) : null)

const capitalize = (value: string) => value.charAt(0).toLocaleUpperCase('tr') + value.slice(1)

const statusLabels: Record<string, string> = {
  Released: 'Yayınlandı',
  'Returning Series': 'Devam ediyor',
  Ended: 'Tamamlandı',
  Canceled: 'İptal edildi',
  'In Production': 'Yapım aşamasında',
  'Post Production': 'Post prodüksiyonda',
  Planned: 'Planlandı',
  Rumored: 'Duyuruldu',
  Pilot: 'Pilot',
}

export const statusLabel = (status: string | null) => (status ? (statusLabels[status] ?? status) : null)

export function releaseDateLabel(date: string | null): string | null {
  if (!date) return null
  const parsed = new Date(`${date}T00:00:00Z`)
  return Number.isNaN(parsed.getTime())
    ? null
    : new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' }).format(parsed)
}

export const formatVotes = (count: number) => `${new Intl.NumberFormat('tr-TR').format(count)} oy`

export const typeLabel = (type: MediaType) => (type === 'TvShow' ? 'Dizi' : 'Film')

const roleLabels: Record<Credit['role'], string> = {
  Director: 'Yönetmen',
  Creator: 'Yaratıcı',
  Writer: 'Senarist',
  Producer: 'Yapımcı',
  Composer: 'Besteci',
  Cast: 'Oyuncu',
}

/** Character for cast, the job for everyone else. */
export const creditCaption = (credit: Credit) =>
  credit.role === 'Cast' ? (credit.character ?? roleLabels.Cast) : roleLabels[credit.role]

/** Directors/creators lead the page's "made by" line. */
export const makers = (credits: readonly Credit[]) => credits.filter((c) => c.role === 'Director' || c.role === 'Creator')

export function externalLinks(externalIds: readonly { provider: string; externalId: string }[]) {
  return externalIds.flatMap(({ provider, externalId }) => {
    if (provider === 'imdb') return [{ label: 'IMDb', href: `https://www.imdb.com/title/${encodeURIComponent(externalId)}/` }]
    if (provider === 'tmdb') {
      const [kind, id] = externalId.split(':')
      return kind && id ? [{ label: 'TMDB', href: `https://www.themoviedb.org/${kind === 'tv' ? 'tv' : 'movie'}/${id}` }] : []
    }
    return []
  })
}

/** Short plain-text description for sharing metadata. */
export function shareDescription(overview: string | null, fallback: string, max = 160) {
  const text = (overview ?? fallback).replace(/\s+/g, ' ').trim()
  return text.length > max ? `${text.slice(0, max - 1).trimEnd()}…` : text
}
