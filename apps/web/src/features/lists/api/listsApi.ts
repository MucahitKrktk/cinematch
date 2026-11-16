import { z } from 'zod'
import { mediaSummarySchema } from '@/entities/media/model'
import { apiRequest } from '@/shared/api/httpClient'

export const listSummarySchema = z.object({
  id: z.string().uuid(),
  name: z.string(),
  description: z.string().nullable(),
  itemCount: z.number().int().nonnegative(),
  /** Small posters of the first titles, in list order (card cover). */
  previewPosters: z.array(z.string().url()),
  createdAtUtc: z.string(),
  updatedAtUtc: z.string(),
  /** Only when the request asked about a title (the "Listeye ekle" picker). */
  containsMedia: z.boolean().nullable(),
  /** Shared by link: anyone may read it at /liste/{id}. */
  isPublic: z.boolean(),
})

const listPageSchema = z.object({
  items: z.array(listSummarySchema),
  page: z.number().int(),
  pageSize: z.number().int(),
  totalCount: z.number().int(),
  hasMore: z.boolean(),
})

const listItemSchema = z.object({
  media: mediaSummarySchema,
  matchPercent: z.number().int().nullable(),
  addedAtUtc: z.string(),
})

const listDetailSchema = z.object({
  list: listSummarySchema,
  items: z.array(listItemSchema),
  page: z.number().int(),
  pageSize: z.number().int(),
  totalCount: z.number().int(),
  hasMore: z.boolean(),
})

const sharedListSchema = listDetailSchema.extend({
  ownerId: z.string().uuid(),
  ownerName: z.string(),
  /** The viewer owns it. */
  isOwner: z.boolean(),
})

const itemChangeSchema = z.object({
  listId: z.string().uuid(),
  mediaId: z.string().uuid(),
  inList: z.boolean(),
  itemCount: z.number().int(),
  updatedAtUtc: z.string(),
})

export type ListSummary = z.infer<typeof listSummarySchema>
export type ListPage = z.infer<typeof listPageSchema>
export type ListItem = z.infer<typeof listItemSchema>
export type ListDetail = z.infer<typeof listDetailSchema>
export type SharedList = z.infer<typeof sharedListSchema>
export type ListItemChange = z.infer<typeof itemChangeSchema>
export interface ListInput {
  name: string
  description: string | null
  /** Left out: the visibility stays as it is. */
  isPublic?: boolean
}

/** Mirrors the API limits (UserList / UserListService). */
export const LIST_LIMITS = { name: 80, description: 300, lists: 100, items: 500 } as const
export const LISTS_PAGE_SIZE = 24
export const LIST_ITEMS_PAGE_SIZE = 48

/** Everything is personal: every key carries the viewer. */
export const listKeys = {
  all: ['lists'] as const,
  viewer: (viewer: string) => [...listKeys.all, viewer] as const,
  pages: (viewer: string) => [...listKeys.viewer(viewer), 'pages'] as const,
  detail: (viewer: string, id: string) => [...listKeys.viewer(viewer), 'detail', id] as const,
  shared: (viewer: string, id: string) => [...listKeys.viewer(viewer), 'shared', id] as const,
  membership: (viewer: string, mediaId: string) => [...listKeys.viewer(viewer), 'membership', mediaId] as const,
}

export const fetchListPage = (page: number, signal?: AbortSignal) =>
  apiRequest(`/lists?page=${page}&pageSize=${LISTS_PAGE_SIZE}`, listPageSchema, { signal })

/** All of the viewer's lists (at most LIST_LIMITS.lists) with whether each holds the title. */
export const fetchMembership = (mediaId: string, signal?: AbortSignal) =>
  apiRequest(`/lists?mediaId=${encodeURIComponent(mediaId)}&pageSize=${LIST_LIMITS.lists}`, listPageSchema, { signal })

export const fetchListDetail = (id: string, page: number, signal?: AbortSignal) =>
  apiRequest(`/lists/${encodeURIComponent(id)}?page=${page}&pageSize=${LIST_ITEMS_PAGE_SIZE}`, listDetailSchema, { signal })

/** A list by its share link: public lists for anyone, any own list for its owner. */
export const fetchSharedList = (id: string, page: number, signal?: AbortSignal) =>
  apiRequest(`/lists/shared/${encodeURIComponent(id)}?page=${page}&pageSize=${LIST_ITEMS_PAGE_SIZE}`, sharedListSchema, { signal })

export const createList = (input: ListInput) => apiRequest('/lists', listSummarySchema, { method: 'POST', body: input })

export const updateList = (id: string, input: ListInput) =>
  apiRequest(`/lists/${encodeURIComponent(id)}`, listSummarySchema, { method: 'PUT', body: input })

export const deleteList = (id: string) => apiRequest(`/lists/${encodeURIComponent(id)}`, z.null(), { method: 'DELETE' })

export const addToList = (id: string, mediaId: string) =>
  apiRequest(`/lists/${encodeURIComponent(id)}/items/${encodeURIComponent(mediaId)}`, itemChangeSchema, { method: 'PUT' })

export const removeFromList = (id: string, mediaId: string) =>
  apiRequest(`/lists/${encodeURIComponent(id)}/items/${encodeURIComponent(mediaId)}`, itemChangeSchema, { method: 'DELETE' })
