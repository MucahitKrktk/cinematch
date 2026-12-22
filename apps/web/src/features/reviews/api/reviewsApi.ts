import { z } from 'zod'
import { mediaTypeSchema } from '@/entities/media/model'
import { reviewSchema } from '@/entities/review/model'
import { interactionStateSchema } from '@/features/interactions/api/interactionsApi'
import { apiRequest } from '@/shared/api/httpClient'

const reviewPageSchema = z.object({
  items: z.array(reviewSchema),
  page: z.number().int(),
  pageSize: z.number().int(),
  totalCount: z.number().int(),
  hasMore: z.boolean(),
})

const communitySchema = z.object({
  ratingCount: z.number().int(),
  average: z.number().nullable(),
  /** Counts for 1…10 (index 0 = rating 1). */
  distribution: z.array(z.number().int()).length(10),
  reviewCount: z.number().int(),
  mine: reviewSchema.nullable(),
})

const myReviewSchema = z.object({
  id: z.string().uuid(),
  mediaId: z.string().uuid(),
  title: z.string(),
  type: mediaTypeSchema,
  year: z.number().int().nullable(),
  posterSmallUrl: z.string().url().nullable(),
  body: z.string(),
  containsSpoilers: z.boolean(),
  rating: z.number().int().nullable(),
  createdAtUtc: z.string(),
  updatedAtUtc: z.string(),
  isEdited: z.boolean(),
  /** A moderator removed it: only its author still sees it. */
  isHidden: z.boolean(),
})

const myReviewPageSchema = z.object({
  items: z.array(myReviewSchema),
  page: z.number().int(),
  pageSize: z.number().int(),
  totalCount: z.number().int(),
  hasMore: z.boolean(),
})

export type ReviewPage = z.infer<typeof reviewPageSchema>
export type Community = z.infer<typeof communitySchema>
export type MyReview = z.infer<typeof myReviewSchema>
export type MyReviewPage = z.infer<typeof myReviewPageSchema>
export type ReportReason = 'Spam' | 'Abuse' | 'Spoiler' | 'Other'
export interface ReviewInput {
  body: string
  containsSpoilers: boolean
  /** The author overrules our spoiler guess for this text. */
  notSpoiler?: boolean
}

export const REVIEW_PAGE_SIZE = 10

export const reviewKeys = {
  all: ['reviews'] as const,
  community: (mediaId: string, viewer: string) => [...reviewKeys.all, 'community', mediaId, viewer] as const,
  list: (mediaId: string, viewer: string) => [...reviewKeys.all, 'list', mediaId, viewer] as const,
  mine: (viewer: string) => [...reviewKeys.all, 'mine', viewer] as const,
}

const media = (id: string) => `/media/${encodeURIComponent(id)}`

export const fetchCommunity = (mediaId: string, signal?: AbortSignal) => apiRequest(`${media(mediaId)}/community`, communitySchema, { signal })

export const fetchReviews = (mediaId: string, page: number, signal?: AbortSignal) =>
  apiRequest(`${media(mediaId)}/reviews?page=${page}&pageSize=${REVIEW_PAGE_SIZE}`, reviewPageSchema, { signal })

export const saveReview = (mediaId: string, input: ReviewInput) =>
  apiRequest(`${media(mediaId)}/review`, reviewSchema, { method: 'PUT', body: input })

export const deleteReview = (mediaId: string) => apiRequest(`${media(mediaId)}/review`, z.null(), { method: 'DELETE' })

export const reportReview = (reviewId: string, reason: ReportReason, note: string) =>
  apiRequest(`/reviews/${encodeURIComponent(reviewId)}/report`, z.null(), {
    method: 'POST',
    body: { reason, ...(note.trim() ? { note: note.trim() } : {}) },
  })

/** Reports a member, or one of their shared lists ([listId]). */
export const reportMember = (userId: string, reason: ReportReason, note: string, listId?: string) =>
  apiRequest(`/users/${encodeURIComponent(userId)}/report`, z.null(), {
    method: 'POST',
    body: { reason, ...(note.trim() ? { note: note.trim() } : {}), ...(listId ? { listId } : {}) },
  })

/** Sets (1–10) or removes (null) the viewer's rating; the response is the full interaction state (rating implies watched). */
export const setRating = (mediaId: string, rating: number | null) =>
  rating === null
    ? apiRequest(`${media(mediaId)}/rating`, interactionStateSchema, { method: 'DELETE' })
    : apiRequest(`${media(mediaId)}/rating`, interactionStateSchema, { method: 'PUT', body: { rating } })

export const fetchMyReviews = (page: number, signal?: AbortSignal) =>
  apiRequest(`/users/me/reviews?page=${page}&pageSize=12`, myReviewPageSchema, { signal })
