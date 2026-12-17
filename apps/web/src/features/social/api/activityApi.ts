import { z } from 'zod'
import { mediaTypeSchema } from '@/entities/media/model'
import { apiRequest } from '@/shared/api/httpClient'

const authorSchema = z.object({ id: z.string().uuid(), displayName: z.string() })

const activityMediaSchema = z.object({
  id: z.string().uuid(),
  title: z.string(),
  type: mediaTypeSchema,
  year: z.number().int().nullable(),
  posterSmallUrl: z.string().url().nullable(),
})

const feedItemSchema = z.object({
  reviewId: z.string().uuid(),
  author: authorSchema,
  media: activityMediaSchema,
  /** At most 600 characters; `bodyTruncated` says the rest is on the title's page. */
  body: z.string(),
  bodyTruncated: z.boolean(),
  containsSpoilers: z.boolean(),
  rating: z.number().int().nullable(),
  createdAtUtc: z.string(),
})

const feedPageSchema = z.object({
  items: z.array(feedItemSchema),
  page: z.number().int(),
  pageSize: z.number().int(),
  totalCount: z.number().int(),
  hasMore: z.boolean(),
})

const notificationSchema = z.object({
  kind: z.enum(['NewFollower', 'FolloweeReview']),
  actor: authorSchema,
  media: activityMediaSchema.nullable(),
  occurredAtUtc: z.string(),
  isUnread: z.boolean(),
})

const notificationsSchema = z.object({ items: z.array(notificationSchema), unreadCount: z.number().int() })
const unreadCountSchema = z.object({ unreadCount: z.number().int() })

export type FeedItem = z.infer<typeof feedItemSchema>
export type Notification = z.infer<typeof notificationSchema>
export type Notifications = z.infer<typeof notificationsSchema>

export const FEED_PAGE_SIZE = 10
/** The API stops counting at 99; the badge then reads "99+". */
export const UNREAD_CAP = 99

/** Personal: every key carries the viewer. */
export const activityKeys = {
  feed: (viewer: string) => ['activity', viewer, 'feed'] as const,
  notifications: (viewer: string) => ['activity', viewer, 'notifications'] as const,
  unread: (viewer: string) => ['activity', viewer, 'unread'] as const,
}

export const fetchFeed = (page: number, signal?: AbortSignal) =>
  apiRequest(`/feed?page=${page}&pageSize=${FEED_PAGE_SIZE}`, feedPageSchema, { signal })

export const fetchNotifications = (signal?: AbortSignal) => apiRequest('/notifications', notificationsSchema, { signal })

export const fetchUnreadCount = (signal?: AbortSignal) => apiRequest('/notifications/unread-count', unreadCountSchema, { signal })

export const markNotificationsSeen = () => apiRequest('/notifications/seen', z.null(), { method: 'POST' })
