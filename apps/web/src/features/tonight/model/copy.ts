import type { MoodKey } from '@/entities/mood/moods'
import type { MediaType } from '@/entities/media/model'
import type { Relaxation, TonightReason } from '../api/tonightApi'
import { moodLabel } from './choices'

const lower = (value: string) => value.toLocaleLowerCase('tr')
const capitalize = (value: string) => value.charAt(0).toLocaleUpperCase('tr') + value.slice(1)

/** "a", "a ve b", "a, b ve c" */
export function joinTr(items: readonly string[]): string {
  return items.length > 1 ? `${items.slice(0, -1).join(', ')} ve ${items.at(-1)}` : (items[0] ?? '')
}

function timePart(reason: TonightReason, type: MediaType): string | null {
  if (type === 'TvShow') return reason.runtimeMinutes ? `bölümleri ${reason.runtimeMinutes} dk` : null
  if (!reason.fitsTime || !reason.timeLimitMinutes) return null
  return reason.timeLimitMinutes % 60 === 0
    ? `${reason.timeLimitMinutes / 60} saat sınırının altında`
    : `${reason.timeLimitMinutes} dakikanın altında`
}

/**
 * "Why this?" sentence — rendered only from the engine's structured reason (no invented claims):
 * taste or mood fit, the time constraint, a similar liked title, the watchlist.
 */
export function pickReason(reason: TonightReason, mood: MoodKey, type: MediaType): string {
  const parts: string[] = []

  if (reason.kind === 'TasteMatch' && reason.tasteGenres.length > 0) {
    parts.push(`${joinTr(reason.tasteGenres.map(lower))} tercihlerine uyuyor`)
  } else if (reason.moodGenres.length > 0) {
    parts.push(`${joinTr(reason.moodGenres.map(lower))} ile ${lower(moodLabel(mood))} bir akşama uyuyor`)
  } else if (reason.kind === 'HighlyRated') {
    parts.push('yüksek puanlı ve çok sevilen bir yapım')
  } else {
    parts.push('bu aralar çok izleniyor')
  }

  const time = timePart(reason, type)
  if (time) parts.push(time)
  if (reason.inWatchlist) parts.push('zaten izleme listendeydi')
  if (reason.kind === 'TasteMatch' && reason.similarTitle) parts.push(`${reason.similarTitle} gibi yapımları daha önce beğendin`)

  // Short on purpose: at most three facts.
  return `${capitalize(joinTr(parts.slice(0, 3)))}.`
}

/** Subtle disclosure of every explicit choice the decision had to loosen. */
export function relaxationNotice(relaxed: readonly Relaxation[], type: MediaType): string | null {
  const names = relaxed.flatMap((r) => {
    switch (r) {
      case 'Runtime':
        return [type === 'TvShow' ? 'bölüm süresi' : 'süre']
      case 'Genre':
        return ['tür']
      case 'Era':
        return ['dönem']
      case 'Mood':
        return ['ruh hali']
      default:
        return []
    }
  })
  const sentences: string[] = []
  if (names.length > 0) {
    sentences.push(`${capitalize(joinTr(names))} ${names.length > 1 ? 'tercihlerini' : 'tercihini'} biraz esneterek seçtik.`)
  }
  if (relaxed.includes('Rewatch')) sentences.push('Daha önce izlemiştin; uygun yeni bir seçenek kalmadığı için yeniden önerdik.')
  return sentences.length > 0 ? sentences.join(' ') : null
}
