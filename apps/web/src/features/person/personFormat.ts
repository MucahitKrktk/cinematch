import type { Person } from './personApi'

const roleLabels: Record<Person['roles'][number], string> = {
  Cast: 'Oyuncu',
  Director: 'Yönetmen',
  Writer: 'Senarist',
  Creator: 'Yaratıcı',
  Producer: 'Yapımcı',
  Composer: 'Besteci',
}

/** "Oyuncu · Yönetmen": the catalog's own credits, never the provider's free-text department. */
export const rolesLine = (roles: Person['roles']) => roles.map((role) => roleLabels[role]).join(' · ')

const day = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' })
const parse = (value: string | null) => {
  if (!value) return null
  const date = new Date(`${value}T00:00:00Z`)
  return Number.isNaN(date.getTime()) ? null : date
}

/** Whole years between two dates (UTC). */
export function yearsBetween(from: Date, to: Date) {
  const years = to.getUTCFullYear() - from.getUTCFullYear()
  const before = to.getUTCMonth() < from.getUTCMonth() || (to.getUTCMonth() === from.getUTCMonth() && to.getUTCDate() < from.getUTCDate())
  return before ? years - 1 : years
}

/** "18 Aralık 1963 (62 yaşında)" · "… – 4 Mart 2016 (71 yaşında öldü)"; null without a birthday. */
export function lifeLine(person: Pick<Person, 'birthday' | 'deathday'>, now = new Date()) {
  const born = parse(person.birthday)
  if (!born) return null
  const died = parse(person.deathday)
  return died
    ? `${day.format(born)} – ${day.format(died)} (${yearsBetween(born, died)} yaşında öldü)`
    : `${day.format(born)} (${yearsBetween(born, now)} yaşında)`
}
