import { z } from 'zod'

export const mediaTypeSchema = z.enum(['Movie', 'TvShow'])

export const ratingSchema = z.object({
  source: z.string(),
  value: z.number(),
})

/** Mirrors the API's MediaSummaryDto (compact card representation). */
export const mediaSummarySchema = z.object({
  id: z.string().uuid(),
  type: mediaTypeSchema,
  title: z.string(),
  year: z.number().int().nullable(),
  runtimeMinutes: z.number().int().nullable(),
  /** Large artwork (hero, swipe card) and small variants (cards, grids, thumbnails); sizes are chosen by the API. */
  posterUrl: z.string().url().nullable(),
  posterSmallUrl: z.string().url().nullable(),
  backdropUrl: z.string().url().nullable(),
  backdropSmallUrl: z.string().url().nullable(),
  tagline: z.string().nullable(),
  genres: z.array(z.string()),
  rating: ratingSchema.nullable(),
})

export type MediaType = z.infer<typeof mediaTypeSchema>
export type MediaRating = z.infer<typeof ratingSchema>
export type MediaSummary = z.infer<typeof mediaSummarySchema>
