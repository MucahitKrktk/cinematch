import { z } from 'zod'

export const reviewSchema = z.object({
  id: z.string().uuid(),
  mediaId: z.string().uuid(),
  author: z.object({ id: z.string().uuid(), displayName: z.string() }),
  body: z.string(),
  containsSpoilers: z.boolean(),
  /** The author's own 1–10 rating of the title, when they gave one. */
  rating: z.number().int().nullable(),
  createdAtUtc: z.string(),
  updatedAtUtc: z.string(),
  isEdited: z.boolean(),
  isMine: z.boolean(),
  viewerReported: z.boolean(),
})

export type Review = z.infer<typeof reviewSchema>

export const MIN_RATING = 1
export const MAX_RATING = 10
export const REVIEW_MAX_LENGTH = 5000
