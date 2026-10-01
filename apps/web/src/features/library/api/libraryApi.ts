import { z } from 'zod'
import { mediaSummarySchema } from '@/entities/media/model'
import { interactionStateSchema } from '@/features/interactions/api/interactionsApi'
import { apiRequest } from '@/shared/api/httpClient'

export const libraryCountsSchema = z.object({
  watchlist: z.number().int(),
  watched: z.number().int(),
  favorites: z.number().int(),
  liked: z.number().int(),
})

export const libraryItemSchema = z.object({
  media: mediaSummarySchema,
  state: interactionStateSchema,
  addedAtUtc: z.string().nullable(),
  matchPercent: z.number().int().nullable(),
})

const libraryPageSchema = z.object({
  items: z.array(libraryItemSchema),
  page: z.number().int(),
  pageSize: z.number().int(),
  totalCount: z.number().int(),
  hasMore: z.boolean(),
  counts: libraryCountsSchema,
})

export type LibraryItem = z.infer<typeof libraryItemSchema>
export type LibraryPage = z.infer<typeof libraryPageSchema>
export type LibraryCounts = z.infer<typeof libraryCountsSchema>

export const libraryKeys = {
  list: (apiQuery: string, viewer: string) => ['library', apiQuery, viewer] as const,
}

export const fetchLibrary = (apiQuery: string, page: number, signal?: AbortSignal) =>
  apiRequest(`/library?${apiQuery}&page=${page}`, libraryPageSchema, { signal })
