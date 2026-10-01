import type { Bucket, Taste } from '../api/profileApi'

const lower = (s: string) => s.toLocaleLowerCase('tr')
const capitalize = (s: string) => s.charAt(0).toLocaleUpperCase('tr') + s.slice(1)

export const eraLabels: Record<string, string> = {
  'pre-1980': '1980 öncesi',
  '1980-1999': '1980–1999',
  '2000-2009': '2000–2009',
  '2010-2019': '2010–2019',
  '2020': '2020+',
}

const eraPhrase: Record<string, string> = {
  'pre-1980': '1980 öncesi yapımlara',
  '1980-1999': '80’ler ve 90’ların yapımlarına',
  '2000-2009': '2000’lerin yapımlarına',
  '2010-2019': '2010’ların yapımlarına',
  '2020': '2020 sonrası yapımlara',
}

export const runtimeLabels: Record<string, string> = {
  short: '90 dk altı',
  standard: '90–120 dk',
  long: '2–2,5 saat',
  epic: '2,5 saat üstü',
}

const DOMINANT_ERA = 0.45
const DOMINANT_TYPE = 0.75
const STRONG_GENRE = 0.25

export function dominant(buckets: readonly Bucket[] | null): Bucket | undefined {
  const top = buckets?.reduce<Bucket | undefined>((best, b) => (!best || b.share > best.share ? b : best), undefined)
  return top && top.share >= DOMINANT_ERA ? top : undefined
}

/**
 * Deterministic, rule-based summary built only from calculated dimensions — no LLM, no personality claims.
 * Returns null when the profile is too young to say anything.
 */
export function tasteSummary(taste: Taste): string | null {
  if (taste.stage === 'Starting') return null
  const sentences: string[] = []

  const [first, second] = taste.topGenres.filter((g) => g.affinity >= STRONG_GENRE).map((g) => lower(g.name))
  if (first && second) sentences.push(`${capitalize(first)} ve ${second} sende öne çıkıyor.`)
  else if (first) sentences.push(`${capitalize(first)} sende öne çıkıyor.`)

  const era = dominant(taste.eras)
  if (era) sentences.push(`${sentences.length ? 'Özellikle ' : ''}${eraPhrase[era.key]} daha sık yöneliyorsun.`.replace(/^ö/, 'Ö'))

  if (taste.types && taste.types.movie >= DOMINANT_TYPE) sentences.push('Filmlere dizilerden daha çok yöneliyorsun.')
  else if (taste.types && taste.types.tvShow >= DOMINANT_TYPE) sentences.push('Dizilere filmlerden daha çok yöneliyorsun.')

  return sentences.length > 0 ? sentences.join(' ') : 'Zevkin tek bir türe bağlı değil; farklı türlerde tercihlerin dengeli.'
}

export const stageCopy: Record<Taste['stage'], { lead: string; emphasis: string }> = {
  Starting: { lead: 'Zevk profilin', emphasis: 'yeni başlıyor' },
  Forming: { lead: 'Zevk profilin', emphasis: 'şekilleniyor' },
  Strong: { lead: 'Güçlü bir', emphasis: 'zevk profili' },
}

export function eraHref(b: Bucket) {
  const params = new URLSearchParams()
  if (b.from !== null) params.set('yearFrom', String(b.from))
  if (b.to !== null) params.set('yearTo', String(b.to))
  return `/discover?${params}`
}

export function runtimeHref(b: Bucket) {
  const params = new URLSearchParams({ type: 'movie' })
  if (b.from !== null) params.set('runtimeMin', String(b.from))
  if (b.to !== null) params.set('runtimeMax', String(b.to))
  return `/discover?${params}`
}
