import { z } from 'zod'
import { mediaSummarySchema } from '@/entities/media/model'
import { confidenceSchema, reasonSchema } from '@/entities/recommendation/model'
import { apiRequest } from '@/shared/api/httpClient'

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
      type: z.enum(['Liked', 'Disliked', 'WatchlistAdded']),
      occurredAtUtc: z.string(),
    }),
  ),
})

export type { MatchConfidence, RecommendationReason } from '@/entities/recommendation/model'
export type SwipeCardData = z.infer<typeof swipeCardSchema>
export type SwipeBatch = z.infer<typeof swipeBatchSchema>

export const swipeQueryKeys = {
  all: ['swipe'] as const,
  candidates: (viewer: string, sessionId: string, epoch: number) => [...swipeQueryKeys.all, viewer, sessionId, epoch] as const,
}

export function fetchSwipeBatch(limit: number, exclude: readonly string[], signal?: AbortSignal) {
  const params = new URLSearchParams({ limit: String(limit) })
  exclude.forEach((id) => params.append('exclude', id))
  return apiRequest(`/swipe?${params}`, swipeBatchSchema, { signal })
}
