import type { InfiniteData } from '@tanstack/react-query'
import type { SwipeType } from '../model/type'
import { swipeQueryKeys, type SwipeBatch } from './swipeApi'

/**
 * The candidate feed's query settings (the hook adds `queryFn`). The type is part of the key, so each type has its own cache entry:
 * a response that arrives late lands under the key it was requested for and can never be mixed into the deck of the type selected
 * now. Nothing is kept once the feed is unobserved (`gcTime: 0`), so switching back starts from a fresh request, not a stale deck.
 */
export function swipeFeedOptions(viewer: string, sessionId: string, epoch: number, type: SwipeType) {
  return {
    queryKey: swipeQueryKeys.candidates(viewer, sessionId, epoch, type),
    initialPageParam: 0,
    getNextPageParam: (last: SwipeBatch, pages: SwipeBatch[]) => (last.hasMore ? pages.length : undefined),
    staleTime: Infinity,
    gcTime: 0, // leaving the page drops the batch; returning fetches what is still unseen
    retry: 1,
  }
}

export type SwipeFeedData = InfiniteData<SwipeBatch, number>
