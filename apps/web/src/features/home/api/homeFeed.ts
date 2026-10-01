import { z } from 'zod'
import { mediaSummarySchema } from '@/entities/media/model'
import { recommendedMediaSchema } from '@/entities/recommendation/model'
import { apiRequest } from '@/shared/api/httpClient'


const rankedMediaSchema = z.object({
  rank: z.number().int().positive(),
  media: mediaSummarySchema,
})

const discoveryCollectionSchema = z.object({
  key: z.string(),
  imageUrl: z.string().url().nullable(),
})

export const homeFeedSchema = z.object({
  featured: z.array(recommendedMediaSchema),
  recommendations: z.array(recommendedMediaSchema),
  trending: z.array(rankedMediaSchema),
  collections: z.array(discoveryCollectionSchema),
  /** Feed titles already in the signed-in viewer's watchlist. */
  inWatchlist: z.array(z.string().uuid()),
})

export type { RecommendedMedia } from '@/entities/recommendation/model'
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
