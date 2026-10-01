import { describe, expect, it } from 'vitest'
import type { TonightReason } from '../api/tonightApi'
import { currentStep, parseChoices, timeOptions, toApiRequest, toSearchParams, without } from './choices'
import { pickReason, relaxationNotice } from './copy'

const reason = (patch: Partial<TonightReason> = {}): TonightReason => ({
  kind: 'Popular',
  tasteGenres: [],
  similarTitle: null,
  moodGenres: [],
  runtimeMinutes: 110,
  timeLimitMinutes: null,
  fitsTime: false,
  inWatchlist: false,
  ...patch,
})

describe('tonight choices', () => {
  it('walks mood → type → time and ignores invalid values', () => {
    expect(currentStep(parseChoices(new URLSearchParams('')))).toBe('mood')
    expect(currentStep(parseChoices(new URLSearchParams('mood=dark&type=boat')))).toBe('type')
    expect(currentStep(parseChoices(new URLSearchParams('mood=dark&type=tv')))).toBe('time')
    expect(currentStep(parseChoices(new URLSearchParams('mood=dark&type=tv&time=any')))).toBeNull()
    expect(parseChoices(new URLSearchParams('mood=dark&era=1850&genre=Bad Genre'))).toEqual({ mood: 'dark' })
  })

  it('serialises canonically and re-opens a single step', () => {
    const choices = parseChoices(new URLSearchParams('era=2020&time=short&mood=fun&type=movie&genre=comedy'))
    expect(toSearchParams(choices).toString()).toBe('mood=fun&type=movie&time=short&genre=comedy&era=2020')
    expect(currentStep(without(choices, 'type'))).toBe('type')
    expect(without(choices, 'type').time).toBe('short')
  })

  it('asks series about episode length, not total runtime', () => {
    expect(timeOptions('tv').map((o) => o.label)).toEqual(['Kısa bölümler', 'Bir saate kadar bölümler', 'Bölüm süresi önemli değil'])
    expect(timeOptions('movie')[0]).toEqual({ value: 'short', label: '90 dk veya daha kısa' })
    expect(timeOptions('any')[1]?.hint).toBe('Dizilerde bölümler ≤ 60 dk')
  })

  it('maps to the API contract', () => {
    expect(toApiRequest({ mood: 'dark', type: 'tv', time: 'medium' }, ['a'], 2)).toEqual({
      mood: 'dark', type: 'TvShow', time: 'Medium', genre: null, era: null, exclude: ['a'], round: 2,
    })
  })
})

describe('pickReason', () => {
  it('explains a taste match with time and a similar title', () => {
    const text = pickReason(
      reason({ kind: 'TasteMatch', tasteGenres: ['Bilim Kurgu', 'Gerilim'], similarTitle: 'Arrival', fitsTime: true, timeLimitMinutes: 120 }),
      'thoughtful', 'Movie')
    expect(text).toBe('Bilim kurgu ve gerilim tercihlerine uyuyor, 2 saat sınırının altında ve Arrival gibi yapımları daha önce beğendin.')
  })

  it('falls back to the mood for guests and describes episodes for series', () => {
    expect(pickReason(reason({ moodGenres: ['Suç', 'Gizem'], runtimeMinutes: 50 }), 'dark', 'TvShow'))
      .toBe('Suç ve gizem ile karanlık bir akşama uyuyor ve bölümleri 50 dk.')
    expect(pickReason(reason({ kind: 'HighlyRated', fitsTime: true, timeLimitMinutes: 90, inWatchlist: true }), 'fun', 'Movie'))
      .toBe('Yüksek puanlı ve çok sevilen bir yapım, 90 dakikanın altında ve zaten izleme listendeydi.')
    expect(pickReason(reason({ kind: 'TasteMatch', tasteGenres: ['Dram'], similarTitle: 'Prisoners', fitsTime: true, timeLimitMinutes: 120, inWatchlist: true }), 'dark', 'Movie'))
      .toBe('Dram tercihlerine uyuyor, 2 saat sınırının altında ve zaten izleme listendeydi.')
  })
})

describe('relaxationNotice', () => {
  it('discloses loosened choices and rewatches', () => {
    expect(relaxationNotice([], 'Movie')).toBeNull()
    expect(relaxationNotice(['Runtime'], 'Movie')).toBe('Süre tercihini biraz esneterek seçtik.')
    expect(relaxationNotice(['Runtime', 'Genre'], 'TvShow')).toBe('Bölüm süresi ve tür tercihlerini biraz esneterek seçtik.')
    expect(relaxationNotice(['Rewatch'], 'Movie')).toMatch(/^Daha önce izlemiştin/)
  })
})
