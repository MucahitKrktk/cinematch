import { z } from 'zod'
import { mediaSummarySchema } from '@/entities/media/model'
import { confidenceSchema, reasonSchema } from '@/entities/recommendation/model'
import { apiRequest } from '@/shared/api/httpClient'
import { toApiRequest, type CompleteChoices } from '../model/choices'

export const relaxationSchema = z.enum(['Runtime', 'Rewatch', 'Genre', 'Era', 'Mood'])

/** Structured "why this?" from the decision engine; runtime/limit are episode values for TV. */
export const tonightReasonSchema = z.object({
  kind: reasonSchema.shape.kind,
  tasteGenres: z.array(z.string()),
  similarTitle: z.string().nullable(),
  moodGenres: z.array(z.string()),
  runtimeMinutes: z.number().int().nullable(),
  timeLimitMinutes: z.number().int().nullable(),
  fitsTime: z.boolean(),
  inWatchlist: z.boolean(),
})

export const tonightPickSchema = z.object({
  media: mediaSummarySchema,
  overview: z.string().nullable(),
  /** Signed-in viewers only; guests never see a personal percentage. */
  matchPercent: z.number().int().nullable(),
  reason: tonightReasonSchema,
  relaxed: z.array(relaxationSchema),
  inWatchlist: z.boolean(),
})

export const tonightDecisionSchema = z.object({
  status: z.enum(['Decided', 'Exhausted', 'Empty']),
  primary: tonightPickSchema.nullable(),
  alternatives: z.array(tonightPickSchema).max(2),
  personalized: z.boolean(),
  confidence: confidenceSchema,
  round: z.number().int(),
  canReroll: z.boolean(),
  moodGenres: z.array(z.object({ slug: z.string(), name: z.string() })),
})

export type Relaxation = z.infer<typeof relaxationSchema>
export type TonightReason = z.infer<typeof tonightReasonSchema>
export type TonightPick = z.infer<typeof tonightPickSchema>
export type TonightDecision = z.infer<typeof tonightDecisionSchema>

export const tonightQueryKeys = {
  all: ['tonight'] as const,
  decision: (viewer: string, choices: string, round: number, shown: readonly string[]) =>
    [...tonightQueryKeys.all, viewer, choices, round, shown] as const,
}

/** The server decides; the client only sends the choices and what this session already showed. */
export const decideTonight = (choices: CompleteChoices, exclude: readonly string[], round: number, signal?: AbortSignal) =>
  apiRequest('/recommendations/tonight', tonightDecisionSchema, { method: 'POST', body: toApiRequest(choices, exclude, round), signal })
