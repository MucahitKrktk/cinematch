import { z } from 'zod'
import { apiRequest } from '@/shared/api/httpClient'

const itemSchema = z.object({
  target: z.enum(['Review', 'Member']),
  id: z.string().uuid(),
  memberId: z.string().uuid(),
  memberName: z.string(),
  memberSuspended: z.boolean(),
  mediaTitle: z.string().nullable(),
  body: z.string().nullable(),
  isRemoved: z.boolean(),
  reports: z.array(
    z.object({
      reason: z.enum(['Spam', 'Abuse', 'Spoiler', 'Other']),
      note: z.string().nullable(),
      createdAtUtc: z.string(),
      listName: z.string().nullable(),
      listDescription: z.string().nullable(),
    }),
  ),
})

const queueSchema = z.object({ items: z.array(itemSchema), hasMore: z.boolean() })

export type ModerationItem = z.infer<typeof itemSchema>
export type ModerationView = 'Open' | 'Removed'
export type ModerationAction = 'Remove' | 'Dismiss' | 'Restore'

export const moderationKeys = {
  all: ['moderation'] as const,
  queue: (viewer: string, view: ModerationView) => [...moderationKeys.all, viewer, view] as const,
}

export const fetchQueue = (view: ModerationView, signal?: AbortSignal) => apiRequest(`/moderation/queue?view=${view}`, queueSchema, { signal })

export const moderate = (target: ModerationItem['target'], id: string, action: ModerationAction) =>
  apiRequest(`/moderation/${target === 'Review' ? 'reviews' : 'members'}/${encodeURIComponent(id)}`, z.null(), { method: 'POST', body: { action } })
