import { z } from 'zod'
import { mediaSummarySchema } from '@/entities/media/model'

export const confidenceSchema = z.enum(['None', 'Low', 'Medium', 'High'])

/** Structured, language-neutral explanation from the API's recommendation engine. */
export const reasonSchema = z.object({
  kind: z.enum(['TasteMatch', 'Exploration', 'HighlyRated', 'Popular', 'BecauseYouLiked']),
  genres: z.array(z.string()),
  similarTitle: z.string().nullable(),
  /** BecauseYouLiked only: the one or two liked titles behind it. */
  likedTitles: z.array(z.string()).nullish(),
})

export type MatchConfidence = z.infer<typeof confidenceSchema>
export type RecommendationReason = z.infer<typeof reasonSchema>

/** A title with the viewer's match percentage (Home rows, similar titles). */
export const recommendedMediaSchema = z.object({
  media: mediaSummarySchema,
  matchPercent: z.number().int().min(0).max(100),
})

export type RecommendedMedia = z.infer<typeof recommendedMediaSchema>
