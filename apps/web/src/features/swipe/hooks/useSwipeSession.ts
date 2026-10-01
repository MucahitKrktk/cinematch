import { useInfiniteQuery, useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useMemo, useReducer, useRef, useState } from 'react'
import { useViewerKey } from '@/features/auth/model/useSession'
import { homeQueryKeys } from '@/features/home/api/homeFeed'
import { applyInteraction } from '@/features/interactions/api/interactionsApi'
import { fetchSwipeBatch, swipeQueryKeys, type SwipeCardData } from '../api/swipeApi'
import {
  BATCH_SIZE,
  buildDeck,
  deckReducer,
  excludeIds,
  initialDeckState,
  isSessionComplete,
  loadStoredSession,
  mergeRecent,
  PREFETCH_AT,
  saveStoredSession,
  type RecentEntry,
  type SwipeDecision,
} from '../model/deck'
import { createDecisionPipeline } from '../model/pipeline'

/**
 * Owns a swipe session: candidate batches, optimistic decisions, persistence and prefetching.
 * Buttons, keyboard, gestures and "+" all end up in `decide` — there is one action pipeline (`model/pipeline`).
 */
export function useSwipeSession() {
  const viewer = useViewerKey()
  const queryClient = useQueryClient()
  const [state, dispatch] = useReducer(deckReducer, undefined, () => initialDeckState(loadStoredSession()))
  const [epoch, setEpoch] = useState(0)
  const watchlistInFlight = useRef(new Set<string>())
  /** Ids the next batch must skip: every card held or decided locally (kept current by an effect). */
  const excludeRef = useRef<string[]>([])

  useEffect(() => saveStoredSession({ sessionId: state.sessionId, evaluated: state.evaluated }), [state.sessionId, state.evaluated])

  const query = useInfiniteQuery({
    queryKey: swipeQueryKeys.candidates(viewer, state.sessionId, epoch),
    initialPageParam: 0,
    queryFn: ({ signal }) => fetchSwipeBatch(BATCH_SIZE, excludeRef.current, signal),
    getNextPageParam: (last, pages) => (last.hasMore ? pages.length : undefined),
    staleTime: Infinity,
    gcTime: 0, // leaving the page drops the batch; returning fetches what is still unseen
    retry: 1,
  })

  const cards = useMemo(() => query.data?.pages.flatMap((p) => p.items) ?? [], [query.data])
  const deck = useMemo(() => buildDeck(cards, state), [cards, state])
  const complete = isSessionComplete(state)

  useEffect(() => {
    excludeRef.current = excludeIds(cards, state)
  }, [cards, state])
  const lastPage = query.data?.pages.at(-1)
  const firstPage = query.data?.pages[0]

  const recent = useMemo(() => {
    const server: RecentEntry[] = (firstPage?.recent ?? []).map((r) => ({
      media: r.media,
      kind: r.type === 'Liked' ? 'like' : r.type === 'Disliked' ? 'dislike' : 'watchlist',
    }))
    return mergeRecent(state.recent, server)
  }, [firstPage, state.recent])

  // Prefetch before the stack runs dry so there is no visible loading between cards.
  const { hasNextPage, isFetchingNextPage, isFetchNextPageError, fetchNextPage } = query
  useEffect(() => {
    if (!complete && deck.length <= PREFETCH_AT && hasNextPage && !isFetchingNextPage && !isFetchNextPageError) {
      void fetchNextPage()
    }
  }, [complete, deck.length, hasNextPage, isFetchingNextPage, isFetchNextPageError, fetchNextPage])

  const invalidateHome = useCallback(
    () => void queryClient.invalidateQueries({ queryKey: homeQueryKeys.all }),
    [queryClient],
  )

  // One pipeline per session hook: it holds the exit lock across renders.
  const [pipeline] = useState(() =>
    createDecisionPipeline({
      dispatch,
      persist: (mediaId, action) => applyInteraction(mediaId, action, 'Swipe'),
      onPersisted: () => void queryClient.invalidateQueries({ queryKey: homeQueryKeys.all }),
    }),
  )
  useEffect(() => pipeline.setComplete(complete), [pipeline, complete])

  /** Returns false when the decision is rejected (another card is still animating out, or the batch is done). */
  const decide = useCallback((card: SwipeCardData, decision: SwipeDecision) => pipeline.decide(card, decision), [pipeline])
  const exited = useCallback((id: string) => pipeline.exited(id), [pipeline])

  const toggleWatchlist = useCallback(
    (card: SwipeCardData) => {
      const { media } = card
      if (watchlistInFlight.current.has(media.id)) return
      const value = !state.watchlist[media.id]
      watchlistInFlight.current.add(media.id)
      dispatch({ type: 'watchlist', media, value })

      applyInteraction(media.id, value ? 'WatchlistAdd' : 'WatchlistRemove', 'Swipe')
        .then(invalidateHome)
        .catch(() => dispatch({ type: 'watchlistFailed', media, value: !value }))
        .finally(() => watchlistInFlight.current.delete(media.id))
    },
    [state.watchlist, invalidateHome],
  )

  const startNewSession = useCallback(() => {
    pipeline.reset()
    dispatch({ type: 'newSession', sessionId: crypto.randomUUID() })
  }, [pipeline])

  const refreshCandidates = useCallback(() => setEpoch((e) => e + 1), [])
  const dismissNotice = useCallback(() => dispatch({ type: 'dismissNotice' }), [])

  return {
    deck,
    exiting: state.exiting,
    evaluated: state.evaluated,
    watchlist: state.watchlist,
    notice: state.notice,
    recent,
    confidence: lastPage?.profile.confidence ?? 'None',
    complete,
    status: query.isPending ? 'loading' : query.isError && cards.length === 0 ? 'error' : 'ready',
    exhausted: !query.isPending && deck.length === 0 && !hasNextPage && !isFetchingNextPage && !complete,
    fetchFailed: isFetchNextPageError && deck.length === 0,
    retry: () => void (cards.length === 0 ? query.refetch() : fetchNextPage()),
    decide,
    exited,
    toggleWatchlist,
    startNewSession,
    refreshCandidates,
    dismissNotice,
  } as const
}
