import { z } from 'zod'
import { apiRequest } from '@/shared/api/httpClient'

export type InteractionAction =
  | 'Like'
  | 'Dislike'
  | 'ClearReaction'
  | 'Skip'
  | 'WatchlistAdd'
  | 'WatchlistRemove'
  | 'Watched'
  | 'Unwatched'
  | 'Favorite'
  | 'Unfavorite'
  /** "Bunu İzle" on a recommendation: an event only, never like/watched. */
  | 'AcceptRecommendation'
export type InteractionSource = 'Home' | 'Swipe' | 'Detail' | 'Search' | 'Library' | 'Tonight' | 'Trends'

export const interactionStateSchema = z.object({
  mediaId: z.string().uuid(),
  isWatched: z.boolean(),
  inWatchlist: z.boolean(),
  isFavorite: z.boolean(),
  reaction: z.enum(['None', 'Like', 'Dislike']),
  rating: z.number().int().nullable(),
})

export type InteractionState = z.infer<typeof interactionStateSchema>

/** Single interaction contract; the server applies domain rules and records the event. */
export const applyInteraction = (mediaId: string, action: InteractionAction, source: InteractionSource) =>
  apiRequest('/interactions', interactionStateSchema, { method: 'POST', body: { mediaId, action, source } })
