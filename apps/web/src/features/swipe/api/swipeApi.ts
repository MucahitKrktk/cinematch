import { z } from 'zod'
import { mediaSummarySchema } from '@/entities/media/model'
import { confidenceSchema, reasonSchema } from '@/entities/recommendation/model'
import { apiRequest } from '@/shared/api/httpClient'
import { apiType, DEFAULT_SWIPE_TYPE, type SwipeType } from '../model/type'

export const swipeCardSchema = z.object({
  media: mediaSummarySchema,
  overview: z.string().nullable(),
  matchPercent: z.number().int().min(0).max(100),
  confidence: confidenceSchema,
  reason: reasonSchema,
})

const swipeBatchSchema = z.object({
  items: z.array(swipeCardSchema),
  hasMore: z.boolean(),
  profile: z.object({ signalCount: z.number().int(), confidence: confidenceSchema }),
  recent: z.array(
    z.object({
      media: mediaSummarySchema,
      type: z.enum(['Liked', 'Disliked', 'Watched', 'WatchlistAdded']),
      occurredAtUtc: z.string(),
    }),
  ),
})

export type { MatchConfidence, RecommendationReason } from '@/entities/recommendation/model'
export type SwipeCardData = z.infer<typeof swipeCardSchema>
export type SwipeBatch = z.infer<typeof swipeBatchSchema>

/** One cache entry per viewer, session, refresh and type: switching type starts a clean feed instead of reusing the other type's cards. */
export const swipeQueryKeys = {
  all: ['swipe'] as const,
  candidates: (viewer: string, sessionId: string, epoch: number, type: SwipeType = DEFAULT_SWIPE_TYPE) =>
    [...swipeQueryKeys.all, viewer, sessionId, epoch, type] as const,
}

export function swipeBatchPath(limit: number, exclude: readonly string[], type: SwipeType = DEFAULT_SWIPE_TYPE) {
  const params = new URLSearchParams({ limit: String(limit) })
  exclude.forEach((id) => params.append('exclude', id))
  const kind = apiType(type)
  if (kind) params.set('type', kind)
  return `/swipe?${params}`
}

export function fetchSwipeBatch(limit: number, exclude: readonly string[], type: SwipeType, signal?: AbortSignal) {
  return apiRequest(swipeBatchPath(limit, exclude, type), swipeBatchSchema, { signal })
}
