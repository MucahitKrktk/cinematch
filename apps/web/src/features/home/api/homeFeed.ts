import { z } from 'zod'
import { mediaSummarySchema } from '@/entities/media/model'
import { reasonSchema, recommendedMediaSchema } from '@/entities/recommendation/model'
import { apiRequest } from '@/shared/api/httpClient'


/** One title for tonight: from the member's list, from what they said is for them, or a recommendation. */
export const homePickSchema = recommendedMediaSchema.extend({
  source: z.enum(['Watchlist', 'Taste', 'Recommendation']),
  reason: reasonSchema.nullable(),
})

const rankedMediaSchema = z.object({
  rank: z.number().int().positive(),
  media: mediaSummarySchema,
})

const discoveryCollectionSchema = z.object({
  key: z.string(),
  imageUrl: z.string().url().nullable(),
})

export const homeFeedSchema = z.object({
  /** What everyone is watching today: a handful of films and series. */
  today: z.array(mediaSummarySchema).default([]),
  featured: z.array(homePickSchema),
  recommendations: z.array(recommendedMediaSchema),
  trending: z.array(rankedMediaSchema),
  collections: z.array(discoveryCollectionSchema),
  /** Feed titles already in the signed-in viewer's watchlist. */
  inWatchlist: z.array(z.string().uuid()),
})

export type { RecommendedMedia } from '@/entities/recommendation/model'
export type HomePick = z.infer<typeof homePickSchema>
export type RankedMedia = z.infer<typeof rankedMediaSchema>
export type DiscoveryCollection = z.infer<typeof discoveryCollectionSchema>
export type HomeFeed = z.infer<typeof homeFeedSchema>

export const homeQueryKeys = {
  all: ['home'] as const,
  /** The feed is personalised, so each viewer gets its own cache entry. */
  feed: (viewer: string) => [...homeQueryKeys.all, 'feed', viewer] as const,
}

export function fetchHomeFeed(signal?: AbortSignal) {
  return apiRequest('/home', homeFeedSchema, { signal })
}
