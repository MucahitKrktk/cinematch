import { moods, type MoodKey } from '@/entities/mood/moods'
import { eraLabels } from '@/features/profile/model/taste'

/**
 * "Bu akşam ne izlesem?" choices. The URL is the only state (shareable, back button walks the steps);
 * the first missing required choice is the current step.
 */
export type TonightType = 'movie' | 'tv' | 'any'
export type TonightTime = 'short' | 'medium' | 'any'
export type TonightStep = 'mood' | 'type' | 'time'

export interface TonightChoices {
  mood?: MoodKey
  type?: TonightType
  time?: TonightTime
  /** Optional refinement: a genre slug from the mood's genres. */
  genre?: string
  /** Optional refinement: a Film DNA era key. */
  era?: string
}

export type CompleteChoices = TonightChoices & { mood: MoodKey; type: TonightType; time: TonightTime }

export const steps: readonly TonightStep[] = ['mood', 'type', 'time']
const types: readonly TonightType[] = ['movie', 'tv', 'any']
const times: readonly TonightTime[] = ['short', 'medium', 'any']
/** Chronological (object key order would put the numeric "2020" first). */
export const eraKeys = ['pre-1980', '1980-1999', '2000-2009', '2010-2019', '2020'].filter((key) => key in eraLabels)

export function parseChoices(params: URLSearchParams): TonightChoices {
  const choices: TonightChoices = {}
  const mood = moods.find((m) => m.key === params.get('mood'))
  if (mood) choices.mood = mood.key
  const type = types.find((t) => t === params.get('type'))
  if (type) choices.type = type
  const time = times.find((t) => t === params.get('time'))
  if (time) choices.time = time
  const genre = params.get('genre')
  if (genre && /^[a-z0-9-]{1,64}$/.test(genre)) choices.genre = genre
  const era = params.get('era')
  if (era && eraKeys.includes(era)) choices.era = era
  return choices
}

/** Canonical order; undefined values are dropped. */
export function toSearchParams(choices: TonightChoices): URLSearchParams {
  const params = new URLSearchParams()
  for (const key of ['mood', 'type', 'time', 'genre', 'era'] as const) {
    const value = choices[key]
    if (value) params.set(key, value)
  }
  return params
}

export function currentStep(choices: TonightChoices): TonightStep | null {
  return steps.find((step) => !choices[step]) ?? null
}

export function isComplete(choices: TonightChoices): choices is CompleteChoices {
  return currentStep(choices) === null
}

/** Re-open one step while keeping every other choice, so answering it returns straight to a decision. */
export function without(choices: TonightChoices, key: keyof TonightChoices): TonightChoices {
  return Object.fromEntries(Object.entries(choices).filter(([k]) => k !== key)) as TonightChoices
}

export interface Refinement {
  genre: string | undefined
  era: string | undefined
}

/** Replaces the optional refinement; undefined clears it. */
export function refine(choices: TonightChoices, { genre, era }: Refinement): TonightChoices {
  return { ...without(without(choices, 'genre'), 'era'), ...(genre && { genre }), ...(era && { era }) }
}

export const moodLabel = (mood: MoodKey) => moods.find((m) => m.key === mood)?.label ?? mood

export const typeOptions: readonly { value: TonightType; label: string }[] = [
  { value: 'movie', label: 'Film' },
  { value: 'tv', label: 'Dizi' },
  { value: 'any', label: 'Fark etmez' },
]

export interface TimeOption {
  value: TonightTime
  label: string
  hint?: string
}

/**
 * A series is watched an episode or two at a time, so for TV the question is episode length —
 * never a pretend "total runtime". Mirrors the API's limits (movie 90 / 120 min, episode 30 / 60 min).
 */
export function timeOptions(type: TonightType): readonly TimeOption[] {
  if (type === 'tv') {
    return [
      { value: 'short', label: 'Kısa bölümler', hint: '30 dakikaya kadar' },
      { value: 'medium', label: 'Bir saate kadar bölümler', hint: '60 dakikaya kadar' },
      { value: 'any', label: 'Bölüm süresi önemli değil' },
    ]
  }
  const seriesHint = (minutes: number) => (type === 'any' ? { hint: `Dizilerde bölümler ≤ ${minutes} dk` } : {})
  return [
    { value: 'short', label: '90 dk veya daha kısa', ...seriesHint(30) },
    { value: 'medium', label: '2 saate kadar', ...seriesHint(60) },
    { value: 'any', label: 'Süre önemli değil' },
  ]
}

export const typeLabel = (type: TonightType) => typeOptions.find((o) => o.value === type)?.label ?? type
export const timeLabel = (type: TonightType, time: TonightTime) => timeOptions(type).find((o) => o.value === time)?.label ?? time

/** Request body for `POST /recommendations/tonight`. */
export function toApiRequest(choices: CompleteChoices, exclude: readonly string[], round: number) {
  return {
    mood: choices.mood,
    type: choices.type === 'movie' ? 'Movie' : choices.type === 'tv' ? 'TvShow' : 'All',
    time: choices.time === 'short' ? 'Short' : choices.time === 'medium' ? 'Medium' : 'Any',
    genre: choices.genre ?? null,
    era: choices.era ?? null,
    exclude,
    round,
  }
}
