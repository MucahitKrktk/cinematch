import { z } from 'zod'
import { mediaSummarySchema } from '@/entities/media/model'
import { apiRequest } from '@/shared/api/httpClient'

export const catalogItemSchema = z.object({
  media: mediaSummarySchema,
  /** Present only for signed-in users (real engine output). */
  matchPercent: z.number().int().nullable(),
})

export const personSummarySchema = z.object({
  id: z.string().uuid(),
  name: z.string(),
  profileUrl: z.string().url().nullable(),
  knownFor: z.array(z.string()),
  credits: z.number().int(),
})

export const catalogSortSchema = z.enum(['Relevance', 'Popularity', 'Rating', 'Newest', 'Match'])

const catalogPageSchema = z.object({
  items: z.array(catalogItemSchema),
  page: z.number().int(),
  pageSize: z.number().int(),
  totalCount: z.number().int(),
  hasMore: z.boolean(),
  sort: catalogSortSchema,
  personalized: z.boolean(),
  person: personSummarySchema.nullable(),
})

const searchResultsSchema = z.object({ media: z.array(catalogItemSchema), people: z.array(personSummarySchema) })

const facetSchema = z.object({ value: z.string(), label: z.string(), count: z.number().int() })
const facetsSchema = z.object({ genres: z.array(facetSchema), languages: z.array(facetSchema), countries: z.array(facetSchema) })

export type CatalogItem = z.infer<typeof catalogItemSchema>
export type PersonSummary = z.infer<typeof personSummarySchema>
export type CatalogPage = z.infer<typeof catalogPageSchema>
export type SearchResults = z.infer<typeof searchResultsSchema>
export type CatalogFacets = z.infer<typeof facetsSchema>

export const catalogKeys = {
  page: (apiQuery: string, viewer: string) => ['catalog', apiQuery, viewer] as const,
  search: (q: string, viewer: string) => ['search', q, viewer] as const,
  facets: ['catalog', 'facets'] as const,
  trending: (viewer: string) => ['search', 'trending', viewer] as const,
}

export const fetchCatalogPage = (apiQuery: string, page: number, signal?: AbortSignal) =>
  apiRequest(`/catalog?${apiQuery}${apiQuery ? '&' : ''}page=${page}`, catalogPageSchema, { signal })

export const fetchSearch = (q: string, signal?: AbortSignal) =>
  apiRequest(`/search?q=${encodeURIComponent(q)}&limit=6`, searchResultsSchema, { signal })

export const fetchFacets = (signal?: AbortSignal) => apiRequest('/catalog/facets', facetsSchema, { signal })
