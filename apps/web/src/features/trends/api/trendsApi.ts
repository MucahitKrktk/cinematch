import { z } from 'zod'
import { mediaSummarySchema, mediaTypeSchema } from '@/entities/media/model'
import { apiRequest } from '@/shared/api/httpClient'

const trendItemSchema = z.object({
  /** Position in the provider's list (1 = most trending). */
  rank: z.number().int().positive(),
  media: mediaSummarySchema,
  /** The provider's own trend score (TMDB popularity) at capture time. */
  providerScore: z.number().nullable(),
  /** CineMatch's personal overlay; signed-in viewers only, never part of the rank. */
  matchPercent: z.number().int().nullable(),
  inWatchlist: z.boolean(),
})

export const trendPageSchema = z.object({
  window: z.enum(['Day', 'Week']),
  type: z.union([z.literal('All'), mediaTypeSchema]),
  /** Provider of the list ("tmdb"); null until a list has been imported. */
  source: z.string().nullable(),
  capturedAtUtc: z.string().nullable(),
  items: z.array(trendItemSchema),
  page: z.number().int(),
  pageSize: z.number().int(),
  totalCount: z.number().int(),
  hasMore: z.boolean(),
  personalized: z.boolean(),
})

export type TrendItem = z.infer<typeof trendItemSchema>
export type TrendPage = z.infer<typeof trendPageSchema>
export type TrendApiQuery = Pick<TrendPage, 'window' | 'type'>

export const trendKeys = {
  all: ['trends'] as const,
  /** Match % and watchlist state are personal, so each viewer gets its own entry. */
  list: (query: TrendApiQuery, viewer: string) => [...trendKeys.all, query.window, query.type, viewer] as const,
}

export const TREND_PAGE_SIZE = 20

export function fetchTrendPage(query: TrendApiQuery, page: number, signal?: AbortSignal) {
  const params = new URLSearchParams({ window: query.window, type: query.type, page: String(page), pageSize: String(TREND_PAGE_SIZE) })
  return apiRequest(`/trends?${params}`, trendPageSchema, { signal })
}
