import { z } from 'zod'
import { apiRequest } from '@/shared/api/httpClient'

/** Public fields only: the API never sends e-mail, sign-in data or interaction history. */
export const userCardSchema = z.object({
  id: z.string().uuid(),
  displayName: z.string(),
  followerCount: z.number().int().nonnegative(),
  isFollowing: z.boolean(),
})

const userPageSchema = z.object({
  items: z.array(userCardSchema),
  page: z.number().int(),
  pageSize: z.number().int(),
  totalCount: z.number().int(),
  hasMore: z.boolean(),
})

const followingPageSchema = userPageSchema.extend({
  followerCount: z.number().int(),
  followingCount: z.number().int(),
})

const publicTasteSchema = z.object({
  stage: z.enum(['Starting', 'Forming', 'Strong']),
  topGenres: z.array(z.object({ slug: z.string(), name: z.string(), share: z.number() })),
  types: z.object({ movie: z.number(), tvShow: z.number() }).nullable(),
  favoriteEra: z.string().nullable(),
})

const publicProfileSchema = z.object({
  id: z.string().uuid(),
  displayName: z.string(),
  followerCount: z.number().int(),
  followingCount: z.number().int(),
  isFollowing: z.boolean(),
  isSelf: z.boolean(),
  /** You blocked this member: only the name is given, so the block can be undone. */
  isBlocked: z.boolean(),
  /** Null while the member's taste is still forming. */
  taste: publicTasteSchema.nullable(),
})

const blockedSchema = z.array(z.object({ id: z.string().uuid(), displayName: z.string(), blockedAtUtc: z.string() }))

const followStateSchema = z.object({
  userId: z.string().uuid(),
  isFollowing: z.boolean(),
  followerCount: z.number().int(),
})

export type UserCard = z.infer<typeof userCardSchema>
export type UserPage = z.infer<typeof userPageSchema>
export type FollowingPage = z.infer<typeof followingPageSchema>
export type PublicProfile = z.infer<typeof publicProfileSchema>
export type PublicTaste = z.infer<typeof publicTasteSchema>
export type FollowState = z.infer<typeof followStateSchema>

export const MIN_QUERY = 2
export const SEARCH_PAGE_SIZE = 20
export const FOLLOWING_PAGE_SIZE = 24

export const socialKeys = {
  all: ['social'] as const,
  viewer: (viewer: string) => [...socialKeys.all, viewer] as const,
  following: (viewer: string) => [...socialKeys.viewer(viewer), 'following'] as const,
  search: (viewer: string, q: string) => [...socialKeys.viewer(viewer), 'search', q] as const,
  blocked: (viewer: string) => [...socialKeys.viewer(viewer), 'blocked'] as const,
  profile: (viewer: string, id: string) => [...socialKeys.viewer(viewer), 'profile', id] as const,
}

export const searchUsers = (q: string, page: number, signal?: AbortSignal) =>
  apiRequest(`/users?${new URLSearchParams({ q, page: String(page), pageSize: String(SEARCH_PAGE_SIZE) })}`, userPageSchema, { signal })

export const fetchFollowing = (page: number, signal?: AbortSignal) =>
  apiRequest(`/users/me/following?page=${page}&pageSize=${FOLLOWING_PAGE_SIZE}`, followingPageSchema, { signal })

export const fetchPublicProfile = (id: string, signal?: AbortSignal) =>
  apiRequest(`/users/${encodeURIComponent(id)}`, publicProfileSchema, { signal })

export const followUser = (id: string) => apiRequest(`/users/${encodeURIComponent(id)}/follow`, followStateSchema, { method: 'PUT' })
export const unfollowUser = (id: string) => apiRequest(`/users/${encodeURIComponent(id)}/follow`, followStateSchema, { method: 'DELETE' })

export const fetchBlocked = (signal?: AbortSignal) => apiRequest('/users/me/blocked', blockedSchema, { signal })
export const blockUser = (id: string) => apiRequest(`/users/${encodeURIComponent(id)}/block`, z.null(), { method: 'PUT' })
export const unblockUser = (id: string) => apiRequest(`/users/${encodeURIComponent(id)}/block`, z.null(), { method: 'DELETE' })
